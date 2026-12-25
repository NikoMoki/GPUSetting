import { Component, useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { Canvas, useFrame, useThree, type RootState } from '@react-three/fiber';
import { OrbitControls, useGLTF } from '@react-three/drei';
import { OBJLoader } from 'three/examples/jsm/loaders/OBJLoader.js';
import { useLoader } from '@react-three/fiber';
import {
  DataTexture,
  Mesh,
  NearestFilter,
  RepeatWrapping,
  RGBAFormat,
  UnsignedByteType,
  type Material,
  type Object3D,
  Texture,
} from 'three';
import { t } from '@/i18n';
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { ErrorState } from '@/components/ui/error';
import { Loading } from '@/components/ui/loading';
import { api } from '@/services/api';
import { GRAPHICS_OPTIONS, type QualityPreset } from '@/constants';
import type {
  BenchmarkConfiguration,
  BenchmarkResult,
  GpuInfo,
  ModelInfo,
  RendererIdentityStatus,
} from '@/types';
import { cn } from '@/lib/utils';

export function TestingPage() {
  const [tab, setTab] = useState<'library' | 'graphics' | 'preview' | 'benchmark'>('library');
  const [models, setModels] = useState<ModelInfo[]>([]);
  const [selectedModel, setSelectedModel] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const [quality, setQuality] = useState<QualityPreset>('Medium');
  const [resolution, setResolution] = useState({ width: 1920, height: 1080 });
  const [graphicsOptions, setGraphicsOptions] = useState<Record<string, boolean>>(
    Object.fromEntries(GRAPHICS_OPTIONS.map((o) => [o.id, ['textures', 'shadows', 'aa'].includes(o.id)]))
  );

  const loadModels = useCallback(async () => {
    try {
      setError(null);
      setModels(await api.getModels());
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : t('error.companion_not_running'));
    }
  }, []);

  useEffect(() => {
    void loadModels();
  }, [loadModels]);

  const handleImport = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const files = Array.from(e.target.files ?? []);
    if (files.length === 0) return;
    const main = files.find((file) => ['glb', 'gltf', 'obj'].includes(file.name.split('.').pop()?.toLowerCase() ?? ''));
    if (!main) {
      setError(t('error.invalid_model'));
      return;
    }
    setError(null);
    try {
      const added = await api.uploadModelFiles(files);
      setModels((m) => [...m, added]);
      setSelectedModel(added.id);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : t('error.invalid_model'));
    } finally {
      e.target.value = '';
    }
  };

  const activeModel = models.find((m) => m.id === selectedModel);

  return (
    <div className="space-y-6">
      <div className="flex flex-col md:flex-row md:items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold">{t('testing.title')}</h1>
          <p className="text-muted-foreground">{t('testing.subtitle')}</p>
        </div>
      </div>

      <div className="flex gap-1 border-b border-border">
        {[
          { id: 'library', label: t('testing.model_library') },
          { id: 'graphics', label: t('testing.graphics_settings') },
          { id: 'preview', label: t('testing.preview') },
          { id: 'benchmark', label: t('testing.benchmark') },
        ].map((item) => (
          <button
            key={item.id}
            onClick={() => setTab(item.id as any)}
            className={cn(
              '-mb-px border-b-2 px-4 py-3 text-sm font-medium transition-colors',
              tab === item.id
                ? 'border-primary text-primary'
                : 'border-transparent text-muted-foreground hover:text-foreground'
            )}
          >
            {item.label}
          </button>
        ))}
      </div>

      {tab === 'library' && (
        <ModelLibrarySection
          models={models}
          selectedModel={selectedModel}
          setSelectedModel={setSelectedModel}
          onImport={handleImport}
          error={error}
          onRetry={() => void loadModels()}
        />
      )}
      {tab === 'graphics' && (
        <GraphicsSettingsSection
          quality={quality}
          setQuality={setQuality}
          resolution={resolution}
          setResolution={setResolution}
          options={graphicsOptions}
          setOptions={setGraphicsOptions}
        />
      )}
      {tab === 'preview' && (
        <PreviewSection
          model={activeModel ?? null}
          quality={quality}
          resolution={resolution}
          setTab={setTab}
        />
      )}
      {tab === 'benchmark' && (
        <BenchmarkSection
          models={models}
          selectedModel={selectedModel}
          setTab={(t: string) => setTab(t as any)}
          quality={quality}
          resolution={resolution}
          options={graphicsOptions}
        />
      )}
    </div>
  );
}

function ModelLibrarySection({
  models,
  selectedModel,
  setSelectedModel,
  onImport,
  error,
  onRetry,
}: {
  models: ModelInfo[];
  selectedModel: string | null;
  setSelectedModel: (id: string | null) => void;
  onImport: (e: React.ChangeEvent<HTMLInputElement>) => void;
  error: string | null;
  onRetry: () => void;
}) {
  const directoryInputRef = useRef<HTMLInputElement>(null);
  useEffect(() => {
    directoryInputRef.current?.setAttribute('webkitdirectory', '');
  }, []);

  if (error) return <ErrorState title={t('common.error')} description={error} onRetry={onRetry} />;
  return (
    <div className="grid gap-6">
      <div className="lg:col-span-2">
        <Card>
          <CardHeader>
            <CardTitle>{t('testing.model_library')}</CardTitle>
            <CardDescription>{t('testing.supported_formats')}</CardDescription>
          </CardHeader>
          <CardContent>
            <div className="flex gap-4 mb-4">
              <input
                type="file"
                accept=".glb,.gltf,.obj,.bin,.mtl,.png,.jpg,.jpeg,.bmp,.webp,.tga,.ktx2"
                multiple
                onChange={onImport}
                className="sr-only"
                id="model-import"
              />
              <Button variant="outline" onClick={() => document.getElementById('model-import')?.click()}>
                <svg className="mr-2 h-4 w-4" fill="none" stroke="currentColor" viewBox="0 0 24 24"><path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M4 16v1a3 3 0 003 3h10a3 3 0 003-3v-1m-4-8l-4-4m0 0L8 8m4-4v12"></path></svg>
                {t('testing.import_model')}
              </Button>
              <Button variant="outline" onClick={() => directoryInputRef.current?.click()}>
                {t('testing.import_model_folder')}
              </Button>
              <Badge variant="secondary">{t('testing.preview_only_note')}</Badge>
            </div>
            <input
              ref={directoryInputRef}
              type="file"
              multiple
              onChange={onImport}
              className="sr-only"
              aria-label={t('testing.import_model_folder')}
            />
            {models.length === 0 ? (
              <div className="text-muted-foreground text-sm text-center py-8">
                No models imported. Import a GLB, GLTF or OBJ model to begin.
              </div>
            ) : (
              <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
                {models.map((m) => (
                  <div
                    key={m.id}
                    onClick={() => setSelectedModel(m.id)}
                    className={cn(
                      'border rounded-xl p-3 cursor-pointer transition-colors hover:bg-accent',
                      selectedModel === m.id ? 'border-primary bg-primary/5' : 'bg-background/50 border-transparent'
                    )}
                  >
                    <div className="flex items-center gap-2 mb-2">
                      <div className="h-8 w-8 rounded bg-secondary flex items-center justify-center">
                        {m.format === 'glb' || m.format === 'gltf' ? '📦' : '📄'}
                      </div>
                      <span className="text-xs text-muted-foreground">{m.format.toUpperCase()}</span>
                    </div>
                    <div className="font-medium truncate">{m.name}</div>
                    <div className="text-xs text-muted-foreground mt-1">
                      {m.fileSizeBytes ? (m.fileSizeBytes / 1024).toFixed(1) + ' KB' : ''}
                      {m.hasTextures ? ' • ' + t('settings.textures') : ''}
                    </div>
                  </div>
                ))}
              </div>
            )}
          </CardContent>
        </Card>
      </div>
      <div className="lg:col-span-1">
        <Card>
          <CardHeader>
            <CardTitle>{t('settings.model_info')}</CardTitle>
          </CardHeader>
          <CardContent>
            {selectedModel ? (
              <div className="space-y-3">
                {(() => {
                  const m = models.find((x) => x.id === selectedModel);
                  if (!m) return null;
                  return (
                    <>
                      <div>
                        <div className="text-xs text-muted-foreground">{t('common.name')}</div>
                        <div className="font-medium">{m.name}</div>
                      </div>
                      <div>
                        <div className="text-xs text-muted-foreground">{t('settings.format')}</div>
                        <div>{m.format.toUpperCase()}</div>
                      </div>
                      <div>
                        <div className="text-xs text-muted-foreground">{t('settings.size')}</div>
                        <div>{m.fileSizeBytes ? (m.fileSizeBytes / 1024).toFixed(1) + ' KB' : '-'}</div>
                      </div>
                      <div>
                        <div className="text-xs text-muted-foreground">{t('settings.textures')}</div>
                        <div>{m.hasTextures ? 'Yes' : 'No'}</div>
                      </div>
                      <Button variant="outline" onClick={() => setSelectedModel(null)} className="w-full">
                        {t('common.back')}
                      </Button>
                    </>
                  );
                })()}
              </div>
            ) : (
              <div className="text-muted-foreground text-sm text-center py-8">
                Select a model to view details.
              </div>
            )}
          </CardContent>
        </Card>
      </div>
    </div>
  );
}

function GraphicsSettingsSection({
  quality,
  setQuality,
  resolution,
  setResolution,
  options,
  setOptions,
}: {
  quality: QualityPreset;
  setQuality: (q: QualityPreset) => void;
  resolution: { width: number; height: number };
  setResolution: (r: { width: number; height: number }) => void;
  options: Record<string, boolean>;
  setOptions: (o: Record<string, boolean>) => void;
}) {
  const presetLabels: Record<QualityPreset, string> = {
    Low: t('testing.low'),
    Medium: t('testing.medium'),
    High: t('testing.high'),
    Ultra: t('testing.ultra'),
  };

  const applyPreset = (p: QualityPreset) => {
    setQuality(p);
    const enabled = p === 'Ultra' || p === 'High';
    setOptions(Object.fromEntries(GRAPHICS_OPTIONS.map((o) => [
      o.id,
      (o.id === 'textures') || (o.id === 'shadows' && enabled) || (o.id === 'aa' && enabled)
    ])));
  };

  return (
    <div className="grid gap-6">
      <div className="lg:col-span-2">
        <Card>
          <CardHeader>
            <CardTitle>{t('testing.graphics_settings')}</CardTitle>
            <CardDescription>Configure rendering quality for Preview and Benchmark</CardDescription>
          </CardHeader>
          <CardContent className="grid grid-cols-1 md:grid-cols-2 gap-6">
            <div className="space-y-4">
              <div className="text-xs font-semibold mb-3 uppercase tracking-wider text-muted-foreground">
                {t('testing.quality')}
              </div>
              <div className="flex gap-2">
                {['Low', 'Medium', 'High', 'Ultra'].map((p) => (
                  <button
                    key={p}
                    onClick={() => applyPreset(p as QualityPreset)}
                    className={cn(
                      'px-3 py-2 rounded-lg text-sm font-medium transition-colors border',
                      quality === p
                        ? 'bg-primary text-primary-foreground border-primary'
                        : 'bg-secondary text-muted-foreground border-secondary hover:text-foreground'
                    )}
                  >
                    {presetLabels[p as QualityPreset]}
                  </button>
                ))}
              </div>
              <div className="mt-6">
                <div className="text-xs font-semibold mb-3 uppercase tracking-wider text-muted-foreground">
                  {t('testing.resolution')}
                </div>
                <div className="flex gap-2">
                  {[
                    { w: 1280, h: 720, label: '720p' },
                    { w: 1920, h: 1080, label: '1080p' },
                    { w: 2560, h: 1440, label: '1440p' },
                  ].map((r) => (
                    <button
                      key={r.label}
                      onClick={() => setResolution({ width: r.w, height: r.h })}
                      className={cn(
                        'px-3 py-2 rounded-lg text-sm font-medium transition-colors border',
                        resolution.width === r.w && resolution.height === r.h
                          ? 'bg-primary text-primary-foreground border-primary'
                          : 'bg-secondary text-muted-foreground border-secondary hover:text-foreground'
                      )}
                    >
                      {r.label}
                    </button>
                  ))}
                </div>
              </div>
            </div>
            <div className="col-span-2">
              <div className="text-xs font-semibold mb-3 uppercase tracking-wider text-muted-foreground">
                Rendering options
              </div>
              <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-5 gap-3">
                {GRAPHICS_OPTIONS.map((opt) => (
                  <label key={opt.id} className="flex items-center gap-2 p-3 rounded-lg bg-background/50 border border-transparent hover:border-border cursor-pointer">
                    <input
                      type="checkbox"
                      disabled={!['textures', 'shadows', 'aa'].includes(opt.id)}
                      checked={options[opt.id] ?? true}
                      onChange={(e) => setOptions({ ...options, [opt.id]: e.target.checked })}
                      className="rounded text-primary"
                    />
                    <span className="text-sm">{opt.label}</span>
                  </label>
                ))}
              </div>
            </div>
          </CardContent>
        </Card>
      </div>
    </div>
  );
}

function PreviewSection({
  model,
  quality,
  resolution,
  setTab,
}: {
  model: ModelInfo | null;
  quality: QualityPreset;
  resolution: { width: number; height: number };
  setTab: (tab: 'library' | 'graphics' | 'preview' | 'benchmark') => void;
}) {
  const [previewActive, setPreviewActive] = useState(false);

  if (!model) {
    return (
      <Card>
        <CardContent className="flex flex-col items-center justify-center text-center py-20">
          <p className="text-lg font-medium mb-2">{t('testing.preview_desc')}</p>
          <p className="text-muted-foreground mb-6">Select a model from the Model Library to preview it.</p>
          <Button onClick={() => setTab('library')}>Go to Model Library</Button>
        </CardContent>
      </Card>
    );
  }

  return (
    <div className="grid gap-6">
      <div className="lg:col-span-2">
        <Card>
          <CardHeader className="flex flex-row items-center justify-between">
            <div>
              <CardTitle>{t('testing.preview')}</CardTitle>
              <CardDescription>{t('testing.preview_desc')}</CardDescription>
            </div>
            <div className="flex gap-2">
              {previewActive ? (
                <Button variant="destructive" onClick={() => setPreviewActive(false)}>
                  {t('testing.stop_preview')}
                </Button>
              ) : (
                <Button onClick={() => setPreviewActive(true)}>
                  {t('testing.start_preview')}
                </Button>
              )}
            </div>
          </CardHeader>
          <CardContent className="h-[600px] rounded-lg bg-zinc-900 flex items-center justify-center relative overflow-hidden">
            {previewActive ? (
              <PreviewViewport model={model} quality={quality} resolution={resolution} />
            ) : (
              <div className="text-center text-muted-foreground">
                <p>Preview inactive. Click Start Preview to open the interactive viewport.</p>
                <p className="text-xs mt-2">{t('testing.preview_only_note')}</p>
              </div>
            )}
          </CardContent>
        </Card>
      </div>
      <div className="lg:col-span-1">
        <Card>
          <CardHeader>
            <CardTitle>{model.name}</CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            <div>
              <div className="text-xs text-muted-foreground">Format</div>
              <div>{model.format.toUpperCase()}</div>
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Quality</div>
              <div>{quality}</div>
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Resolution</div>
              <div>{resolution.width} × {resolution.height}</div>
            </div>
            <p className="text-xs text-muted-foreground mt-4">
              Use orbit controls to rotate and zoom. This is visualization only — no benchmark is run.
            </p>
          </CardContent>
        </Card>
      </div>
    </div>
  );
}

function PreviewViewport({
  model,
  quality,
  resolution,
}: {
  model: ModelInfo | null;
  quality: QualityPreset;
  resolution: { width: number; height: number };
}) {
  const Model = () => {
    if (model?.format === 'obj') {
      const object = useLoader(OBJLoader, model.filePath);
      return <primitive object={object} />;
    }
    if (model?.format === 'glb' || model?.format === 'gltf') {
      const gltf = useGLTF(model.filePath);
      return <primitive object={gltf.scene} />;
    }
    return null;
  };

  return (
    <div className="w-full h-full">
      <Canvas
        camera={{ position: [3, 2, 5], fov: 50 }}
        gl={{ antialias: quality === 'High' || quality === 'Ultra' }}
        shadows={quality === 'High' || quality === 'Ultra'}
        dpr={1}
        style={{ width: `${resolution.width}px`, height: `${resolution.height}px`, maxWidth: '100%', maxHeight: '100%' }}
      >
        <color attach="background" args={['#18181b']} />
        <ambientLight intensity={0.6} />
        <directionalLight position={[5, 8, 5]} intensity={1.2} castShadow />
        <group>
          <Model />
        </group>
        <gridHelper args={[20, 20, '#52525b', '#27272a']} />
        <OrbitControls makeDefault />
      </Canvas>
      <div className="absolute left-3 bottom-3 rounded-md bg-black/60 px-3 py-2 text-xs text-muted-foreground">
        {model?.name} • {quality} • {resolution.width}×{resolution.height} • Preview only
      </div>
    </div>
  );
}

function BenchmarkCaptureViewport({
  mode,
  model,
  modelId,
  durationSeconds,
  warmupSeconds,
  gpu,
  quality,
  resolution,
  options,
  onComplete,
  onRenderError,
  onIdentityStatus,
}: {
  mode: 'Standard' | 'Custom';
  model: ModelInfo | null;
  modelId: string | null;
  durationSeconds: number;
  warmupSeconds: number;
  gpu: GpuInfo | null;
  quality: QualityPreset;
  resolution: { width: number; height: number };
  options: Record<string, boolean>;
  onComplete: (
    frames: Array<{ frameTimeMs: number; isWarmup: boolean }>,
    metadata: {
      renderWidth: number;
      renderHeight: number;
      devicePixelRatio: number;
      durationSeconds: number;
      drawCalls: number;
      triangleCount: number;
      modelId: string | null;
      webGlVersion: string | null;
      webGlVendor: string | null;
      webGlRenderer: string | null;
      unmaskedVendor: string | null;
      unmaskedRenderer: string | null;
      rendererIdentityStatus: 'Unknown' | 'PossibleMatch' | 'Mismatch';
      contextAttributesJson: string;
    }
  ) => void;
  onRenderError: (error: Error) => void;
  onIdentityStatus: (status: RendererIdentityStatus) => void;
}) {
  const framesRef = useRef<Array<{ frameTimeMs: number; isWarmup: boolean }>>([]);
  const completedRef = useRef(false);
  const previousFrameTimeRef = useRef<number | null>(null);
  const startTimeRef = useRef<number | null>(null);
  const measurementStartRef = useRef<number | null>(null);
  const reportIdentity = useCallback((state: RootState) => {
    const gl = state.gl.getContext();
    const debugInfo = gl.getExtension('WEBGL_debug_renderer_info') as {
      UNMASKED_VENDOR_WEBGL: number;
      UNMASKED_RENDERER_WEBGL: number;
    } | null;
    const unmaskedVendor = debugInfo
      ? gl.getParameter(debugInfo.UNMASKED_VENDOR_WEBGL) as string
      : null;
    const unmaskedRenderer = debugInfo
      ? gl.getParameter(debugInfo.UNMASKED_RENDERER_WEBGL) as string
      : null;
    onIdentityStatus(getRendererIdentityStatus(gpu, unmaskedVendor, unmaskedRenderer));
  }, [gpu, onIdentityStatus]);

  const Capture = () => {
    const state = useThree();
    useEffect(() => {
      const canvas = state.gl.domElement;
      const handleContextLost = (event: Event) => {
        event.preventDefault();
        if (completedRef.current) return;
        completedRef.current = true;
        onRenderError(new Error(t('testing.renderer_context_lost')));
      };
      canvas.addEventListener('webglcontextlost', handleContextLost, false);
      return () => canvas.removeEventListener('webglcontextlost', handleContextLost, false);
    }, [state.gl, onRenderError]);

    useFrame((state) => {
      if (completedRef.current) return;
      const now = performance.now();
      const startTime = startTimeRef.current ?? now;
      if (startTimeRef.current === null) startTimeRef.current = startTime;
      if (state.gl.domElement.width !== resolution.width ||
          state.gl.domElement.height !== resolution.height ||
          state.gl.getPixelRatio() !== 1) {
        completedRef.current = true;
        onRenderError(new Error(t('testing.renderer_resolution_mismatch')));
        return;
      }

      const previous = previousFrameTimeRef.current;
      const warmupComplete = now - startTime >= warmupSeconds * 1000;
      if (previous !== null && now > previous && !warmupComplete) {
        framesRef.current.push({ frameTimeMs: now - previous, isWarmup: true });
      }
      previousFrameTimeRef.current = now;

      if (!warmupComplete) return;

      if (measurementStartRef.current === null) {
        measurementStartRef.current = now;
        reportIdentity(state);
        return;
      }
      if (previous !== null && now > previous) {
        framesRef.current.push({ frameTimeMs: now - previous, isWarmup: false });
      }

      const measurementDurationSeconds = (now - measurementStartRef.current) / 1000;
      if (measurementDurationSeconds >= durationSeconds) {
        completedRef.current = true;
        const context = state.gl.getContext();
        const debugInfo = context.getExtension('WEBGL_debug_renderer_info') as {
          UNMASKED_VENDOR_WEBGL: number;
          UNMASKED_RENDERER_WEBGL: number;
        } | null;
        const unmaskedVendor = debugInfo
          ? context.getParameter(debugInfo.UNMASKED_VENDOR_WEBGL) as string
          : null;
        const unmaskedRenderer = debugInfo
          ? context.getParameter(debugInfo.UNMASKED_RENDERER_WEBGL) as string
          : null;
        onComplete(framesRef.current.slice(), {
          renderWidth: state.gl.domElement.width,
          renderHeight: state.gl.domElement.height,
          devicePixelRatio: state.gl.getPixelRatio(),
          durationSeconds: measurementDurationSeconds,
          drawCalls: state.gl.info.render.calls,
          triangleCount: state.gl.info.render.triangles,
          modelId,
          webGlVersion: context.getParameter(context.VERSION) as string,
          webGlVendor: context.getParameter(context.VENDOR) as string,
          webGlRenderer: context.getParameter(context.RENDERER) as string,
          unmaskedVendor,
          unmaskedRenderer,
          rendererIdentityStatus: getRendererIdentityStatus(gpu, unmaskedVendor, unmaskedRenderer),
          contextAttributesJson: JSON.stringify(state.gl.getContextAttributes() ?? {}),
        });
      }
    });
    return null;
  };

  const scale = Math.min(420 / resolution.width, 280 / resolution.height, 1);
  return (
    <BenchmarkViewportErrorBoundary onError={onRenderError}>
      <div className="h-[300px] w-full overflow-hidden rounded-lg bg-zinc-900">
        <div
          style={{
            width: `${resolution.width}px`,
            height: `${resolution.height}px`,
            transform: `scale(${scale})`,
            transformOrigin: 'top left',
          }}
        >
          <Canvas
            camera={{ position: [3, 2, 5], fov: 50 }}
            gl={{
              antialias: options.aa ?? (quality === 'High' || quality === 'Ultra'),
              powerPreference: 'high-performance',
            }}
            shadows={options.shadows ?? (quality === 'High' || quality === 'Ultra')}
            dpr={1}
            style={{ width: '100%', height: '100%' }}
          >
            <color attach="background" args={['#18181b']} />
            <ambientLight intensity={0.6} />
            <directionalLight position={[5, 8, 5]} intensity={1.2} castShadow={options.shadows ?? true} />
            {mode === 'Standard' ? <StandardBenchmarkScene /> : <BenchmarkModel model={model} textures={options.textures ?? true} />}
            <gridHelper args={[20, 20, '#52525b', '#27272a']} />
            <Capture />
          </Canvas>
        </div>
      </div>
    </BenchmarkViewportErrorBoundary>
  );
}

function getRendererIdentityStatus(
  gpu: GpuInfo | null,
  vendor: string | null,
  renderer: string | null
): Exclude<RendererIdentityStatus, 'VerifiedMatch'> {
  if (!gpu) return 'Unknown';
  if (!vendor && !renderer) return 'Unknown';
  const reported = `${vendor ?? ''} ${renderer ?? ''}`.toLowerCase();
  const vendors: Record<GpuInfo['manufacturer'], string[]> = {
    NVIDIA: ['nvidia', 'geforce', 'quadro'],
    AMD: ['amd', 'ati', 'radeon'],
    Intel: ['intel', 'arc'],
    Unknown: [],
  };
  const selectedTerms = vendors[gpu.manufacturer];
  const selectedVendorReported = selectedTerms.some((term) => reported.includes(term));
  const anotherVendorReported = Object.entries(vendors)
    .filter(([manufacturer]) => manufacturer !== gpu.manufacturer && manufacturer !== 'Unknown')
    .some(([, terms]) => terms.some((term) => reported.includes(term)));
  if (selectedVendorReported) return 'PossibleMatch';
  if (anotherVendorReported) return 'Mismatch';
  return 'Unknown';
}

function rendererIdentityTranslationKey(status?: string): string {
  const key = status === 'VerifiedMatch'
    ? 'verified_match'
    : status === 'PossibleMatch'
      ? 'possible_match'
      : status === 'Mismatch'
        ? 'mismatch'
        : 'unknown';
  return `testing.renderer_identity_${key}`;
}

class BenchmarkViewportErrorBoundary extends Component<
  { children: React.ReactNode; onError: (error: Error) => void },
  { failed: boolean }
> {
  state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  componentDidCatch(error: Error) {
    this.props.onError(error);
  }

  render() {
    return this.state.failed
      ? <div role="alert" className="p-4 text-sm text-destructive">{t('testing.renderer_failed')}</div>
      : this.props.children;
  }
}

function StandardBenchmarkScene() {
  const texture = useMemo(() => {
    const pixels = new Uint8Array(4 * 4 * 4);
    for (let y = 0; y < 4; y += 1) {
      for (let x = 0; x < 4; x += 1) {
        const offset = (y * 4 + x) * 4;
        const color = (x + y) % 2 === 0 ? 220 : 70;
        pixels[offset] = color;
        pixels[offset + 1] = color;
        pixels[offset + 2] = color;
        pixels[offset + 3] = 255;
      }
    }
    const generated = new DataTexture(pixels, 4, 4, RGBAFormat, UnsignedByteType);
    generated.wrapS = RepeatWrapping;
    generated.wrapT = RepeatWrapping;
    generated.magFilter = NearestFilter;
    generated.minFilter = NearestFilter;
    generated.repeat.set(6, 6);
    generated.needsUpdate = true;
    return generated;
  }, []);
  useEffect(() => () => texture.dispose(), [texture]);

  return (
    <group>
      <mesh position={[-1.2, 0, 0]} castShadow receiveShadow>
        <icosahedronGeometry args={[0.8, 3]} />
        <meshStandardMaterial color="#3b82f6" map={texture} roughness={0.35} metalness={0.2} />
      </mesh>
      <mesh position={[1.2, 0, 0]} rotation={[0.4, 0.6, 0.2]} castShadow receiveShadow>
        <torusKnotGeometry args={[0.55, 0.18, 160, 24]} />
        <meshStandardMaterial color="#f97316" map={texture} roughness={0.4} metalness={0.3} />
      </mesh>
      <mesh position={[0, -1.3, -0.8]} rotation={[-Math.PI / 2, 0, 0]} receiveShadow>
        <planeGeometry args={[8, 8]} />
        <meshStandardMaterial color="#27272a" map={texture} roughness={0.8} />
      </mesh>
    </group>
  );
}

function BenchmarkModel({ model, textures }: { model: ModelInfo | null; textures: boolean }) {
  if (!model) return null;
  if (model.format === 'obj') return <ObjBenchmarkModel model={model} textures={textures} />;
  if (model.format === 'glb' || model.format === 'gltf')
    return <GltfBenchmarkModel model={model} textures={textures} />;
  return null;
}

function ObjBenchmarkModel({ model, textures }: { model: ModelInfo; textures: boolean }) {
  const source = useLoader(OBJLoader, model.filePath);
  const object = useConfiguredObject(source, textures);
  return <primitive object={object} />;
}

function GltfBenchmarkModel({ model, textures }: { model: ModelInfo; textures: boolean }) {
  const gltf = useGLTF(model.filePath);
  const object = useConfiguredObject(gltf.scene, textures);
  return <primitive object={object} />;
}

function useConfiguredObject(source: Object3D, texturesEnabled: boolean) {
  const object = useMemo(() => source.clone(true), [source, texturesEnabled]);
  useLayoutEffect(() => {
    object.traverse((child) => {
      if (!(child instanceof Mesh)) return;
      const materials = Array.isArray(child.material) ? child.material : [child.material];
      const configured = materials.map((material) => {
        const clone = material.clone();
        if (!texturesEnabled) {
          const textured = clone as Material & Partial<Record<TextureMapProperty, Texture | null>>;
          for (const property of textureMapProperties) {
            if (textured[property] instanceof Texture) textured[property] = null;
          }
        }
        clone.needsUpdate = true;
        return clone;
      });
      child.material = Array.isArray(child.material) ? configured : configured[0];
    });
  }, [object, texturesEnabled]);
  return object;
}

const textureMapProperties = [
  'map',
  'alphaMap',
  'aoMap',
  'bumpMap',
  'displacementMap',
  'emissiveMap',
  'envMap',
  'lightMap',
  'metalnessMap',
  'normalMap',
  'roughnessMap',
] as const;
type TextureMapProperty = (typeof textureMapProperties)[number];

function BenchmarkSection({
  models,
  selectedModel,
  setTab,
  quality,
  resolution,
  options,
}: {
  models: ModelInfo[];
  selectedModel: string | null;
  setTab: (tab: string) => void;
  quality: QualityPreset;
  resolution: { width: number; height: number };
  options: Record<string, boolean>;
}) {
  const [running, setRunning] = useState(false);
  const [result, setResult] = useState<BenchmarkResult | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [duration, setDuration] = useState(60);
  const [warmup, setWarmup] = useState(5);
  const [measuring, setMeasuring] = useState(false);
  const [benchmarkMode, setBenchmarkMode] = useState<'Standard' | 'Custom'>('Custom');
  const [gpus, setGpus] = useState<GpuInfo[]>([]);
  const [selectedGpuId, setSelectedGpuId] = useState('');
  const [rendererIdentityStatus, setRendererIdentityStatus] = useState<RendererIdentityStatus>('Unknown');
  const activeRunRef = useRef(false);
  const mountedRef = useRef(true);

  useEffect(() => {
    let active = true;
    api.detectGpus()
      .then((detected) => {
        if (!active) return;
        setGpus(detected);
        setSelectedGpuId((current) => current || detected[0]?.id || '');
      })
      .catch((err: unknown) => {
        if (active) setError(err instanceof Error ? err.message : t('error.companion_not_running'));
      });
    return () => {
      active = false;
    };
  }, []);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      if (activeRunRef.current) {
        void api.completeBenchmark(true).catch((err: unknown) => {
          console.error('Could not cancel benchmark after leaving the page.', err);
        });
      }
    };
  }, []);

  const handleRun = async () => {
    if (benchmarkMode === 'Custom' && !selectedModel) {
      setError(t('testing.model_required'));
      return;
    }
    setRunning(true);
    setMeasuring(false);
    setError(null);
    setResult(null);
    try {
      const detectedGpus = await api.detectGpus();
      setGpus(detectedGpus);
      const selectedGpu = detectedGpus.find((gpu) => gpu.id === selectedGpuId);
      if (!selectedGpu) {
        setSelectedGpuId('');
        throw new Error(t('testing.gpu_disappeared'));
      }
      const modelId = benchmarkMode === 'Custom' ? selectedModel : null;
      const config: BenchmarkConfiguration = {
        name: benchmarkMode === 'Standard'
          ? 'Standard renderer benchmark'
          : `Renderer benchmark - ${models.find((m) => m.id === selectedModel)?.name}`,
        mode: benchmarkMode,
        sceneId: benchmarkMode === 'Standard' ? 'builtin-standard' : `model:${modelId}`,
        modelId: modelId ?? undefined,
        qualityPreset: benchmarkMode === 'Standard' ? 'High' : quality,
        resolutionWidth: benchmarkMode === 'Standard' ? 1920 : resolution.width,
        resolutionHeight: benchmarkMode === 'Standard' ? 1080 : resolution.height,
        durationSeconds: benchmarkMode === 'Standard' ? 60 : duration,
        warmupSeconds: benchmarkMode === 'Standard' ? 5 : warmup,
        renderingOptions: benchmarkMode === 'Standard'
          ? { textures: true, shadows: true, aa: true }
          : {
              textures: options.textures ?? true,
              shadows: options.shadows ?? false,
              aa: options.aa ?? false,
            },
        gpuId: selectedGpu.id,
      };
      activeRunRef.current = true;
      await api.startBenchmark(config);
      if (!mountedRef.current) {
        await api.completeBenchmark(true);
        activeRunRef.current = false;
        return;
      }
      setMeasuring(true);
    } catch (err: unknown) {
      activeRunRef.current = false;
      setError(err instanceof Error ? err.message : t('testing.benchmark_failed'));
      setRunning(false);
    }
  };

  const handleMeasured = async (
    frames: Array<{ frameTimeMs: number; isWarmup: boolean }>,
    rendererMetadata: {
      renderWidth: number;
      renderHeight: number;
      devicePixelRatio: number;
      durationSeconds: number;
      drawCalls: number;
      triangleCount: number;
      modelId: string | null;
      webGlVersion: string | null;
      webGlVendor: string | null;
      webGlRenderer: string | null;
      unmaskedVendor: string | null;
      unmaskedRenderer: string | null;
      rendererIdentityStatus: 'Unknown' | 'PossibleMatch' | 'Mismatch';
      contextAttributesJson: string;
    }
  ) => {
    try {
      await api.submitBenchmarkFrames(frames, rendererMetadata);
      const response = await api.completeBenchmark(false);
      if (!response.success) {
        activeRunRef.current = false;
        setError(response.errorMessage || t('testing.benchmark_failed'));
        return;
      }
      setResult(response.result);
      activeRunRef.current = false;
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : t('testing.benchmark_failed');
      try {
        await api.completeBenchmark(true);
        activeRunRef.current = false;
        setError(message);
        setMeasuring(false);
        setRunning(false);
      } catch (cancelError: unknown) {
        const cancelMessage = cancelError instanceof Error ? cancelError.message : t('testing.benchmark_failed');
        setError(`${message} The benchmark could not be cancelled: ${cancelMessage}`);
      }
    } finally {
      if (!activeRunRef.current) {
        setMeasuring(false);
        setRunning(false);
      }
    }
  };

  const handleCancel = async () => {
    try {
      await api.completeBenchmark(true);
      activeRunRef.current = false;
      setMeasuring(false);
      setRunning(false);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : t('testing.benchmark_failed'));
    }
  };

  const selectedGpu = gpus.find((gpu) => gpu.id === selectedGpuId) ?? null;

  return (
    <div className="grid gap-6">
      <div className="lg:col-span-2">
        <Card>
          <CardHeader>
            <CardTitle>{t('testing.benchmark')}</CardTitle>
            <CardDescription>{t('testing.benchmark_desc')}</CardDescription>
          </CardHeader>
          <CardContent className="grid grid-cols-1 md:grid-cols-4 gap-4 items-end">
            <div>
              <div className="text-xs text-muted-foreground mb-1">{t('testing.benchmark_mode')}</div>
              <select
                value={benchmarkMode}
                onChange={(e) => setBenchmarkMode(e.target.value as 'Standard' | 'Custom')}
                className="h-10 w-full rounded-md border border-input bg-background px-3 text-sm"
                disabled={running}
              >
                <option value="Standard">{t('testing.standard_fixed')}</option>
                <option value="Custom">{t('testing.custom')}</option>
              </select>
            </div>
            <div>
              <div className="text-xs text-muted-foreground mb-1">{t('testing.duration_seconds')}</div>
              <input
                type="number"
                value={duration}
                min={1}
                max={3600}
                onChange={(e) => {
                  const value = Number(e.target.value || 1);
                  if (Number.isFinite(value)) setDuration(Math.min(3600, Math.max(1, value)));
                }}
                className="h-10 w-full rounded-md border border-input bg-background px-3 text-sm"
                disabled={running || benchmarkMode === 'Standard'}
              />
            </div>
            <div>
              <div className="text-xs text-muted-foreground mb-1">{t('testing.warmup_seconds')}</div>
              <input
                type="number"
                value={warmup}
                min={0}
                max={120}
                onChange={(e) => {
                  const value = Number(e.target.value || 0);
                  if (Number.isFinite(value)) setWarmup(Math.min(120, Math.max(0, value)));
                }}
                className="h-10 w-full rounded-md border border-input bg-background px-3 text-sm"
                disabled={running || benchmarkMode === 'Standard'}
              />
            </div>
            <div>
              <div className="text-xs text-muted-foreground mb-1">GPU</div>
              <select
                value={selectedGpuId}
                onChange={(event) => setSelectedGpuId(event.target.value)}
                className="h-10 w-full rounded-md border border-input bg-background px-3 text-sm"
                disabled={running}
              >
                {gpus.map((gpu) => (
                  <option key={gpu.id} value={gpu.id}>{gpu.model}</option>
                ))}
              </select>
            </div>
            <div className="flex gap-2">
              <Button
                onClick={handleRun}
                disabled={running || !selectedGpuId || (benchmarkMode === 'Custom' && !selectedModel)}
                className="w-full"
              >
                {running ? t('testing.benchmark_running') : t('testing.start_benchmark')}
              </Button>
              <Button variant="outline" onClick={() => setTab('library')} disabled={running || !selectedModel}>
                Change model
              </Button>
              {measuring && (
                <Button variant="destructive" onClick={handleCancel}>
                  Cancel
                </Button>
              )}
            </div>
            {benchmarkMode === 'Custom' && !selectedModel && <p className="text-xs text-muted-foreground mt-2">Select a model in the Model Library.</p>}
          </CardContent>
        </Card>
        {measuring && (
          <Card>
            <CardHeader>
              <CardTitle>{t('testing.live_benchmark')}</CardTitle>
              <CardDescription>
                {t('testing.renderer_cadence_note')}
              </CardDescription>
            </CardHeader>
            <CardContent className="space-y-3">
              <div className="flex flex-wrap items-center gap-2 text-sm">
                <span className="text-muted-foreground">{t('testing.renderer_identity')}:</span>
                <Badge variant={rendererIdentityStatus === 'Mismatch' ? 'destructive' : 'secondary'}>
                  {t(rendererIdentityTranslationKey(rendererIdentityStatus))}
                </Badge>
                {selectedGpu && <span className="text-muted-foreground">{selectedGpu.model}</span>}
              </div>
              <BenchmarkCaptureViewport
                mode={benchmarkMode}
                model={benchmarkMode === 'Custom' ? models.find((m) => m.id === selectedModel) ?? null : null}
                modelId={benchmarkMode === 'Custom' ? selectedModel : null}
                durationSeconds={benchmarkMode === 'Standard' ? 60 : duration}
                warmupSeconds={benchmarkMode === 'Standard' ? 5 : warmup}
                gpu={selectedGpu}
                quality={benchmarkMode === 'Standard' ? 'High' : quality}
                resolution={benchmarkMode === 'Standard' ? { width: 1920, height: 1080 } : resolution}
                options={benchmarkMode === 'Standard' ? { textures: true, shadows: true, aa: true } : options}
                onComplete={handleMeasured}
                onIdentityStatus={setRendererIdentityStatus}
                onRenderError={(renderError) => {
                  setError(renderError.message || t('testing.renderer_failed'));
                  void handleCancel();
                }}
              />
              <p className="text-xs text-muted-foreground">{t('testing.renderer_identity_limit')}</p>
            </CardContent>
          </Card>
        )}
      </div>
      <div className="lg:col-span-1">
        <Card>
          <CardHeader>
            <CardTitle>{t('benchmark.report')}</CardTitle>
          </CardHeader>
          <CardContent>
            {error && <ErrorState title={t('common.error')} description={error} />}
            {running && <Loading />}
            {result && (
              <div className="space-y-3">
                <div className="flex justify-between text-sm">
                  <span className="text-muted-foreground">{t('benchmark.avg_fps')}</span>
                  <span className="font-mono">{result.averageFps ?? t('benchmark.unavailable')}</span>
                </div>
                <div className="flex justify-between text-sm">
                  <span className="text-muted-foreground">{t('benchmark.min_fps')}</span>
                  <span className="font-mono">{result.minFps ?? t('benchmark.unavailable')}</span>
                </div>
                <div className="flex justify-between text-sm">
                  <span className="text-muted-foreground">{t('benchmark.max_fps')}</span>
                  <span className="font-mono">{result.maxFps ?? t('benchmark.unavailable')}</span>
                </div>
                <div className="flex justify-between text-sm">
                  <span className="text-muted-foreground">{t('benchmark.frame_time')}</span>
                  <span className="font-mono">{result.averageFrameTimeMs ?? t('benchmark.unavailable')} ms</span>
                </div>
                <div className="flex justify-between text-sm">
                  <span className="text-muted-foreground">{t('benchmark.temperature')}</span>
                  <span className="font-mono">{result.avgTemperatureC ?? t('benchmark.unavailable')} °C</span>
                </div>
                <div className="flex justify-between text-sm">
                  <span className="text-muted-foreground">{t('benchmark.actual_render_size')}</span>
                  <span className="font-mono">{result.resolutionWidth}×{result.resolutionHeight}</span>
                </div>
                <div className="flex justify-between text-sm">
                  <span className="text-muted-foreground">{t('benchmark.measured_duration')}</span>
                  <span className="font-mono">{result.durationSeconds.toFixed(2)} s</span>
                </div>
                <div className="flex justify-between text-sm">
                  <span className="text-muted-foreground">{t('benchmark.frame_time_p50')}</span>
                  <span className="font-mono">{result.configurationSnapshot.frame_time_p50_ms ?? t('benchmark.unavailable')} ms</span>
                </div>
                <div className="flex justify-between text-sm">
                  <span className="text-muted-foreground">{t('benchmark.frame_time_p95')}</span>
                  <span className="font-mono">{result.configurationSnapshot.frame_time_p95_ms ?? t('benchmark.unavailable')} ms</span>
                </div>
                <div className="flex justify-between text-sm">
                  <span className="text-muted-foreground">{t('benchmark.frame_time_p99')}</span>
                  <span className="font-mono">{result.configurationSnapshot.frame_time_p99_ms ?? t('benchmark.unavailable')} ms</span>
                </div>
                <div className="space-y-1 border-t pt-3 text-xs">
                  <div className="text-muted-foreground">{t('testing.renderer_identity')}</div>
                  <div>{t(rendererIdentityTranslationKey(result.configurationSnapshot.renderer_identity_status))}</div>
                  <div className="break-words font-mono">{result.configurationSnapshot.webgl_unmasked_renderer || result.configurationSnapshot.webgl_renderer || t('benchmark.unavailable')}</div>
                  <div className="text-muted-foreground">{t('testing.telemetry_adapter_note')}</div>
                </div>
                <Button variant="outline" onClick={() => setTab('library')} className="w-full mt-3">
                  View results
                </Button>
              </div>
            )}
          </CardContent>
        </Card>
      </div>
    </div>
  );
}
