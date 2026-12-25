using Companion.API;
using Companion.API.Controllers;
using Companion.Benchmark;
using Companion.Hardware;
using Companion.Monitoring;
using Companion.Profiles;
using Companion.Security;
using Companion.Storage;
using Companion.Storage.Repositories;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// Bind only to localhost - never expose hardware control to remote networks.
var bindAddress = builder.Configuration.GetValue<string>("Companion:BindAddress") ?? "127.0.0.1";
var port = builder.Configuration.GetValue<int?>("Companion:Port") ?? LocalHostPolicy.DefaultPort;

if (!LocalHostPolicy.IsLocalBindAddress(bindAddress))
{
    Console.Error.WriteLine($"[SECURITY] Refusing to bind to non-local address: {bindAddress}");
    Environment.Exit(1);
}

builder.WebHost.UseUrls($"http://{bindAddress}:{port}");

builder.Services.AddSingleton<DatabaseContext>(sp =>
{
    var configuredPath = builder.Configuration.GetValue<string>("Companion:DatabasePath");
    var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    var dbPath = string.IsNullOrWhiteSpace(configuredPath)
        ? Path.Combine(localAppData, "GPUSetting", "companion.db")
        : configuredPath.Replace("%LOCALAPPDATA%", localAppData, StringComparison.OrdinalIgnoreCase);
    return new DatabaseContext(dbPath);
});

builder.Services.AddSingleton(sp =>
{
    var mockOnly = sp.GetRequiredService<IConfiguration>().GetValue<bool>("Companion:MockOnly");
    return new GpuAdapterManager(mockOnly);
});
builder.Services.AddSingleton<GpuMonitoringService>();
builder.Services.AddSingleton(sp => new GpuProfileService(
    sp.GetRequiredService<GpuProfileRepository>(),
    sp.GetRequiredService<GpuAdapterManager>()));
builder.Services.AddSingleton(sp => new GraphicsProfileService(
    sp.GetRequiredService<GraphicsProfileRepository>()));
builder.Services.AddSingleton<BenchmarkEngine>();
builder.Services.AddSingleton<LocalAccessTokenService>();
builder.Services.AddSingleton<OriginValidator>();

// Repositories (scoped per request is fine; singleton ok for this local app)
builder.Services.AddSingleton<GpuProfileRepository>();
builder.Services.AddSingleton<GraphicsProfileRepository>();
builder.Services.AddSingleton<BenchmarkRepository>();
builder.Services.AddSingleton<ModelRepository>();
builder.Services.AddSingleton<AppSettingRepository>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(options =>
{
    options.AddPolicy("GpuSettingFrontend", policy =>
        policy.WithOrigins(
            "http://127.0.0.1:47123",
            "http://localhost:47123",
            "http://127.0.0.1:5173",
            "http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

var frontendDirectories = new[]
{
    Path.Combine(app.Environment.ContentRootPath, "frontend"),
    Path.Combine(app.Environment.ContentRootPath, "wwwroot"),
    Path.Combine(app.Environment.ContentRootPath, "..", "..", "..", "frontend", "dist"),
    Path.Combine(Environment.CurrentDirectory, "frontend", "dist")
};
var frontendDirectory = frontendDirectories
    .Select(Path.GetFullPath)
    .FirstOrDefault(Directory.Exists);

app.UseWebSockets();

if (frontendDirectory != null)
{
    app.UseDefaultFiles(new DefaultFilesOptions
    {
        FileProvider = new PhysicalFileProvider(frontendDirectory)
    });
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(frontendDirectory)
    });
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("GpuSettingFrontend");

// Security middleware: enforce local-only and origin validation.
app.Use(async (context, next) =>
{
    var origin = context.Request.Headers["Origin"].FirstOrDefault();
    var tokenService = context.RequestServices.GetRequiredService<LocalAccessTokenService>();
    var originValidator = context.RequestServices.GetRequiredService<OriginValidator>();

    // Reject remote host headers.
    var host = context.Request.Host.Host;
    if (!LocalHostPolicy.IsLocalBindAddress(host) && host != "localhost")
    {
        context.Response.StatusCode = 403;
        await context.Response.WriteAsync("Forbidden: remote access not allowed.");
        return;
    }

    // Telemetry WebSocket and public info endpoints do not require a token.
    var path = context.Request.Path.Value ?? string.Empty;
    if (!path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) && path != "/api")
    {
        await next();
        return;
    }
    bool isPublic = path == "/api/health"
        || path == "/api/token"
        || path == "/api/ws"
        || (path.StartsWith("/api/model/", StringComparison.OrdinalIgnoreCase) && path.EndsWith("/file", StringComparison.OrdinalIgnoreCase));

    if (!isPublic)
    {
        if (!originValidator.IsOriginAllowed(origin))
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsync("Forbidden: origin not allowed.");
            return;
        }
        var token = context.Request.Headers["X-Access-Token"].FirstOrDefault();
        if (!tokenService.ValidateToken(token))
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsync("Unauthorized: valid access token required.");
            return;
        }
    }

    await next();
});

app.MapControllers();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", local = true }));

// Issue a short-lived access token to the local frontend.
app.MapPost("/api/token", (HttpContext context, LocalAccessTokenService tokens, OriginValidator origins) =>
{
    var origin = context.Request.Headers["Origin"].FirstOrDefault();
    if (!origins.IsOriginAllowed(origin))
        return Results.Json(new { error = "Forbidden: origin not allowed." }, statusCode: 403);
    var token = tokens.IssueToken();
    return Results.Ok(new { token, expires_in_minutes = 10 });
});

// WebSocket endpoint for real-time telemetry.
app.MapGet("/api/ws", async (HttpContext context,
    GpuMonitoringService monitoring,
    GpuAdapterManager adapterManager) =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    using var webSocket = await context.WebSockets.AcceptWebSocketAsync();
    var tokenService = context.RequestServices.GetRequiredService<LocalAccessTokenService>();
    var originValidator = context.RequestServices.GetRequiredService<OriginValidator>();

    var origin = context.Request.Headers["Origin"].FirstOrDefault();
    var token = context.Request.Query["token"].FirstOrDefault();
    if (!originValidator.IsOriginAllowed(origin) || !tokenService.ValidateToken(token))
    {
        await webSocket.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.PolicyViolation, "Unauthorized", CancellationToken.None);
        return;
    }

    using var cts = new CancellationTokenSource();
    var sendBuffer = new byte[4096];

    // Send telemetry for all detected GPUs every second.
    _ = Task.Run(async () =>
    {
        try
        {
            while (webSocket.State == System.Net.WebSockets.WebSocketState.Open && !cts.Token.IsCancellationRequested)
            {
                foreach (var gpu in adapterManager.DetectAll())
                {
                    var adapter = adapterManager.GetAdapterForGpu(gpu);
                    if (adapter == null) continue;
                    var telemetry = adapter.ReadTelemetry(gpu);
                    var json = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        type = "telemetry",
                        gpu = new { gpu.Id, gpu.Model, gpu.Manufacturer },
                        telemetry
                    });
                    var bytes = System.Text.Encoding.UTF8.GetBytes(json);
                    if (webSocket.State != System.Net.WebSockets.WebSocketState.Open) break;
                    await webSocket.SendAsync(new ArraySegment<byte>(bytes),
                        System.Net.WebSockets.WebSocketMessageType.Text, true, cts.Token);
                }
                await Task.Delay(1000, cts.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"WebSocket telemetry error: {ex.Message}");
        }
    }, cts.Token);

    // Receive loop to keep the connection alive and detect client disconnect.
    var receiveBuffer = new byte[4096];
    while (webSocket.State == System.Net.WebSockets.WebSocketState.Open)
    {
        var result = await webSocket.ReceiveAsync(new ArraySegment<byte>(receiveBuffer), cts.Token);
        if (result.MessageType == System.Net.WebSockets.WebSocketMessageType.Close)
        {
            await webSocket.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "Client closed", CancellationToken.None);
            break;
        }
    }
    cts.Cancel();
});

if (frontendDirectory != null)
{
    app.MapFallbackToFile("index.html", new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(frontendDirectory)
    });
}

app.Run();
