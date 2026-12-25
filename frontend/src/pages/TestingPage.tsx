import { useEffect, useRef, useState } from 'react';
import { Canvas, useFrame } from '@react-three/fiber';
import { OrbitControls, useGLTF } from '@react-three/drei';
import { OBJLoader } from 'three/examples/jsm/loaders/OBJLoader.js';
import { useLoader } from '@react-three/fiber';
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
import type { ModelInfo, BenchmarkConfiguration } from '@/types';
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

  useEffect(() => {
    api.getModels().then(setModels).catch(() => {});
  }, []);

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
    } catch (err: any) {
      setError(err.message || t('error.invalid_model'));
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
}: {
  models: ModelInfo[];
  selectedModel: string | null;
  setSelectedModel: (id: string | null) => void;
  onImport: (e: React.ChangeEvent<HTMLInputElement>) => void;
  error: string | null;
}) {
  if (error) return <ErrorState title={t('common.error')} description={error} onRetry={() => {}} />;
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
              <Badge variant="secondary">{t('testing.preview_only_note')}</Badge>
            </div>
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
  model,
  durationSeconds,
  quality,
  resolution,
  onComplete,
}: {
  model: ModelInfo | null;
  durationSeconds: number;
  quality: QualityPreset;
  resolution: { width: number; height: number };
  onComplete: (frames: Array<{ fps: number; frameTimeMs: number }>) => void;
}) {
  const framesRef = useRef<Array<{ fps: number; frameTimeMs: number }>>([]);
  const completedRef = useRef(false);

  const Capture = () => {
    useFrame((state, delta) => {
      if (completedRef.current) return;
      if (delta > 0) {
        framesRef.current.push({
          fps: 1 / delta,
          frameTimeMs: delta * 1000,
        });
      }
      if (state.clock.elapsedTime >= durationSeconds) {
        completedRef.current = true;
        onComplete(framesRef.current.slice());
      }
    });
    return null;
  };

  const BenchmarkModel = () => {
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
      <BenchmarkModel />
      <gridHelper args={[20, 20, '#52525b', '#27272a']} />
      <Capture />
    </Canvas>
  );
}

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
  const [result, setResult] = useState<any>(null);
  const [error, setError] = useState<string | null>(null);
  const [duration, setDuration] = useState(60);
  const [measuring, setMeasuring] = useState(false);
  const [benchmarkMode, setBenchmarkMode] = useState<'Standard' | 'Custom'>('Custom');

  const sceneId = selectedModel ? `scene-${selectedModel}` : 'scene-default';

  const handleRun = async () => {
    if (!selectedModel) {
      setError('Select a model first.');
      return;
    }
    setRunning(true);
    setMeasuring(false);
    setError(null);
    setResult(null);
    try {
      const gpus = await api.detectGpus();
      if (!gpus.length) throw new Error('No supported GPU detected.');
      const detectedGpuId = gpus[0].id;
      const config: BenchmarkConfiguration = {
        name: `Benchmark - ${models.find((m) => m.id === selectedModel)?.name}`,
        mode: benchmarkMode,
        sceneId: benchmarkMode === 'Standard' ? 'builtin-standard' : sceneId,
        qualityPreset: benchmarkMode === 'Standard' ? 'High' : quality,
        resolutionWidth: benchmarkMode === 'Standard' ? 1920 : resolution.width,
        resolutionHeight: benchmarkMode === 'Standard' ? 1080 : resolution.height,
        durationSeconds: benchmarkMode === 'Standard' ? 60 : duration,
        renderingOptions: options,
        gpuId: detectedGpuId,
      };
      await api.startBenchmark(config);
      setMeasuring(true);
    } catch (err: any) {
      setError(err.message || t('testing.benchmark_failed'));
      setRunning(false);
    }
  };

  const handleMeasured = async (frames: Array<{ fps: number; frameTimeMs: number }>) => {
    try {
      await api.submitBenchmarkFrames(frames);
      const response = await api.completeBenchmark(false);
      setResult(response.result);
    } catch (err: any) {
      setError(err.message || t('testing.benchmark_failed'));
    } finally {
      setMeasuring(false);
      setRunning(false);
    }
  };

  const handleCancel = async () => {
    try {
      await api.completeBenchmark(true);
    } catch {
      // The benchmark may already have completed or been disconnected.
    } finally {
      setMeasuring(false);
      setRunning(false);
    }
  };

  return (
    <div className="grid gap-6">
      <div className="lg:col-span-2">
        <Card>
          <CardHeader>
            <CardTitle>{t('testing.benchmark')}</CardTitle>
            <CardDescription>{t('testing.benchmark_desc')}</CardDescription>
          </CardHeader>
          <CardContent className="grid grid-cols-1 md:grid-cols-3 gap-4 items-end">
            <div>
              <div className="text-xs text-muted-foreground mb-1">Benchmark mode</div>
              <select
                value={benchmarkMode}
                onChange={(e) => setBenchmarkMode(e.target.value as 'Standard' | 'Custom')}
                className="h-10 w-full rounded-md border border-input bg-background px-3 text-sm"
              >
                <option value="Standard">Standard — fixed conditions</option>
                <option value="Custom">Custom</option>
              </select>
            </div>
            <div>
              <div className="text-xs text-muted-foreground mb-1">Duration (seconds)</div>
              <input
                type="number"
                value={duration}
                onChange={(e) => setDuration(Math.max(10, Number(e.target.value || 10)))}
                className="h-10 w-full rounded-md border border-input bg-background px-3 text-sm"
                disabled={benchmarkMode === 'Standard'}
              />
            </div>
            <div className="flex gap-2">
              <Button
                onClick={handleRun}
                disabled={running || !selectedModel}
                className="w-full"
              >
                {running ? t('testing.benchmark_running') : t('testing.start_benchmark')}
              </Button>
              <Button variant="outline" onClick={() => setTab('library')} disabled={!selectedModel}>
                Change model
              </Button>
              {measuring && (
                <Button variant="destructive" onClick={handleCancel}>
                  Cancel
                </Button>
              )}
            </div>
            {!selectedModel && <p className="text-xs text-muted-foreground mt-2">Select a model in the Model Library.</p>}
          </CardContent>
        </Card>
        {measuring && (
          <Card>
            <CardHeader>
              <CardTitle>Live benchmark</CardTitle>
              <CardDescription>
                Frames are measured by the renderer. No synthetic FPS values are used.
              </CardDescription>
            </CardHeader>
            <CardContent className="h-[420px] p-0 overflow-hidden">
              <BenchmarkCaptureViewport
                model={models.find((m) => m.id === selectedModel) ?? null}
                durationSeconds={benchmarkMode === 'Standard' ? 60 : duration}
                quality={quality}
                resolution={benchmarkMode === 'Standard' ? { width: 1920, height: 1080 } : resolution}
                onComplete={handleMeasured}
              />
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
