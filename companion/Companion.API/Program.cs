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
using System.ComponentModel;
using System.Diagnostics;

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
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LocalAccessTokenService>();
builder.Services.AddSingleton<BootstrapSecretService>();
builder.Services.AddSingleton<OriginValidator>();

// Repositories (scoped per request is fine; singleton ok for this local app)
builder.Services.AddSingleton<GpuProfileRepository>();
builder.Services.AddSingleton<GraphicsProfileRepository>();
builder.Services.AddSingleton<BenchmarkRepository>();
builder.Services.AddSingleton<ModelRepository>();
builder.Services.AddSingleton<ModelStorageService>();
builder.Services.AddSingleton<AppSettingRepository>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
    options.MultipartBodyLengthLimit = 500L * 1024 * 1024);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(options =>
{
    options.AddPolicy("GpuSettingFrontend", policy =>
        policy.WithOrigins(
            "http://127.0.0.1:47123",
            "http://localhost:47123",
            "http://127.0.0.1:5173",
            "http://localhost:5173",
            "https://127.0.0.1:5173",
            "https://localhost:5173")
            .AllowCredentials()
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();
var bootstrap = app.Services.GetRequiredService<BootstrapSecretService>();
bootstrap.Create();
app.Services.GetRequiredService<ModelStorageService>()
    .MigrateLegacyModels(app.Services.GetRequiredService<ModelRepository>());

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

// Enforce host/origin checks before static files can short-circuit the pipeline.
app.Use(async (context, next) =>
{
    var host = context.Request.Host.Host.Trim('[', ']').ToLowerInvariant();
    if (!LocalHostPolicy.IsLocalBindAddress(host))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsync("Forbidden: remote access not allowed.");
        return;
    }

    var origin = context.Request.Headers["Origin"].FirstOrDefault();
    var origins = context.RequestServices.GetRequiredService<OriginValidator>();
    if (!string.IsNullOrWhiteSpace(origin) && !origins.IsOriginAllowed(origin))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsync("Forbidden: origin not allowed.");
        return;
    }

    if (HttpMethods.IsGet(context.Request.Method) &&
        context.Request.Path == "/" &&
        context.Request.Headers["Sec-Fetch-Dest"] == "document" &&
        context.Request.Headers["Sec-Fetch-Mode"] == "navigate" &&
        context.Request.Headers["Sec-Fetch-Site"] == "none" &&
        bootstrap.TryGetDeliverySecret(out var secret, out var expiresAt))
    {
        var options = BootstrapCookieOptions(context.Request.IsHttps);
        options.Expires = new DateTimeOffset(expiresAt, TimeSpan.Zero);
        options.MaxAge = expiresAt - DateTime.UtcNow;
        context.Response.Cookies.Append("gpust_bootstrap", secret, options);
    }

    await next();
});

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

    var path = context.Request.Path.Value ?? string.Empty;
    if (!path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) && path != "/api")
    {
        await next();
        return;
    }
    var isHealthCheck = HttpMethods.IsGet(context.Request.Method)
        && path.Equals("/api/health", StringComparison.OrdinalIgnoreCase);
    var isBootstrap = HttpMethods.IsPost(context.Request.Method)
        && path.Equals("/api/session/bootstrap", StringComparison.OrdinalIgnoreCase);
    var requiresOrigin = isBootstrap ||
        HttpMethods.IsPost(context.Request.Method) ||
        HttpMethods.IsPut(context.Request.Method) ||
        HttpMethods.IsPatch(context.Request.Method) ||
        HttpMethods.IsDelete(context.Request.Method) ||
        context.WebSockets.IsWebSocketRequest;

    if (!isHealthCheck && !isBootstrap)
    {
        if ((requiresOrigin && !originValidator.IsOriginAllowed(origin)) ||
            (!string.IsNullOrWhiteSpace(origin) && !originValidator.IsOriginAllowed(origin)))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("Forbidden: origin not allowed.");
            return;
        }
        var token = context.Request.Cookies["gpust_session"];
        if (!tokenService.TryValidateToken(token, out var expiresAt))
        {
            context.Response.Cookies.Delete("gpust_session", SessionCookieOptions(context.Request.IsHttps));
            context.Response.StatusCode = 401;
            await context.Response.WriteAsync("Unauthorized: a valid local session is required.");
            return;
        }

        if (!path.Equals("/api/session/revoke", StringComparison.OrdinalIgnoreCase) &&
            !path.Equals("/api/ws", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.OnStarting(() =>
            {
                var options = SessionCookieOptions(context.Request.IsHttps);
                options.Expires = new DateTimeOffset(expiresAt, TimeSpan.Zero);
                options.MaxAge = expiresAt - DateTime.UtcNow;
                context.Response.Cookies.Append("gpust_session", token!, options);
                return Task.CompletedTask;
            });
        }
    }
    else if (isBootstrap && !originValidator.IsOriginAllowed(origin))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsync("Forbidden: origin not allowed.");
        return;
    }

    await next();
});

app.MapControllers();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", local = true }));

// The launch proof is delivered in a short-lived HttpOnly cookie, never in a URL or page script.
app.MapPost("/api/session/bootstrap", (
    HttpContext context,
    BootstrapSecretService bootstrap,
    LocalAccessTokenService tokens,
    OriginValidator origins) =>
{
    var origin = context.Request.Headers["Origin"].FirstOrDefault();
    if (!origins.IsOriginAllowed(origin))
        return Results.Json(new { error = "Forbidden: origin not allowed." }, statusCode: StatusCodes.Status403Forbidden);

    var existingToken = context.Request.Cookies["gpust_session"];
    if (tokens.TryValidateToken(existingToken, out var existingExpiry))
    {
        var existingOptions = SessionCookieOptions(context.Request.IsHttps);
        existingOptions.Expires = new DateTimeOffset(existingExpiry, TimeSpan.Zero);
        existingOptions.MaxAge = existingExpiry - DateTime.UtcNow;
        context.Response.Cookies.Append("gpust_session", existingToken!, existingOptions);
        return Results.Ok(new { expires_at = existingExpiry });
    }

    if (!bootstrap.Consume(context.Request.Cookies["gpust_bootstrap"]))
        return Results.Json(
            new { error = "The launch authorization is invalid or expired." },
            statusCode: StatusCodes.Status401Unauthorized);

    var token = tokens.IssueToken();
    if (!tokens.TryValidateToken(token, out var expiresAt))
        return Results.Problem(statusCode: StatusCodes.Status500InternalServerError, title: "Could not create a local session.");

    var cookieOptions = SessionCookieOptions(context.Request.IsHttps);
    cookieOptions.Expires = new DateTimeOffset(expiresAt, TimeSpan.Zero);
    cookieOptions.MaxAge = expiresAt - DateTime.UtcNow;
    context.Response.Cookies.Append("gpust_session", token, cookieOptions);
    context.Response.Cookies.Delete("gpust_bootstrap", BootstrapCookieOptions(context.Request.IsHttps));
    return Results.Ok(new { expires_at = expiresAt });
});

app.MapPost("/api/session/revoke", (HttpContext context, LocalAccessTokenService tokens) =>
{
    tokens.RevokeToken(context.Request.Cookies["gpust_session"]);
    context.Response.Cookies.Delete("gpust_session", SessionCookieOptions(context.Request.IsHttps));
    return Results.NoContent();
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

var openBrowser = builder.Configuration.GetValue<bool?>("Companion:OpenBrowser")
    ?? !app.Environment.IsDevelopment();
app.Lifetime.ApplicationStarted.Register(() =>
{
    if (!openBrowser || frontendDirectory == null) return;

    var browserHost = bindAddress.Contains(':') ? $"[{bindAddress}]" : bindAddress;
    var launchUri = $"http://{browserHost}:{port}/";
    try
    {
        Process.Start(new ProcessStartInfo(launchUri) { UseShellExecute = true });
    }
    catch (Win32Exception ex)
    {
        app.Logger.LogError(ex, "Could not launch the GPUSetting UI in the default browser.");
    }
    catch (InvalidOperationException ex)
    {
        app.Logger.LogError(ex, "Could not launch the GPUSetting UI in the default browser.");
    }
});

app.Run();

static CookieOptions SessionCookieOptions(bool secure) => new()
{
    HttpOnly = true,
    Secure = secure,
    SameSite = SameSiteMode.Strict,
    Path = "/api",
    IsEssential = true
};

static CookieOptions BootstrapCookieOptions(bool secure) => new()
{
    HttpOnly = true,
    Secure = secure,
    SameSite = SameSiteMode.Strict,
    Path = "/api/session/bootstrap",
    IsEssential = true
};

public partial class Program { }
