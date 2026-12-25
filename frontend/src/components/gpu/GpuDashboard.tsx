import { useState, useEffect, useCallback } from 'react';
import { t } from '@/i18n';
import {
  Card,
  CardContent,
  CardDescription,
  CardFooter,
  CardHeader,
  CardTitle,
} from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { ErrorState } from '@/components/ui/error';
import { Loading } from '@/components/ui/loading';
import { api } from '@/services/api';
import type { GpuInfo, GpuTelemetry, GpuSettings, GpuCapabilityReport } from '@/types';
import { TelemetryChart } from './TelemetryChart';
import { GpuProfiles } from './GpuProfiles';
import { formatNumber } from '@/lib/utils';

type TelemetryPoint = {
  timestamp: string;
  temperature?: number;
  gpu_usage?: number;
  vram_usage?: number;
  core_clock?: number;
  memory_clock?: number;
  power?: number;
  fan_speed?: number;
};

export function GpuDashboard() {
  const [gpus, setGpus] = useState<GpuInfo[]>([]);
  const [selectedGpu, setSelectedGpu] = useState<string | null>(null);
  const [telemetry, setTelemetry] = useState<GpuTelemetry | null>(null);
  const [capabilities, setCapabilities] = useState<GpuCapabilityReport | null>(null);
  const [settings, setSettings] = useState<GpuSettings | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [history, setHistory] = useState<TelemetryPoint[]>([]);
  const [applying, setApplying] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const detected = await api.detectGpus();
      setGpus(detected);
      if (detected.length > 0 && !selectedGpu) {
        setSelectedGpu(detected[0].id);
      }
    } catch (e: any) {
      setError(e.message || t('error.companion_not_running'));
    } finally {
      setLoading(false);
    }
  }, [selectedGpu]);

  useEffect(() => {
    load();
  }, [load]);

  useEffect(() => {
    if (!selectedGpu) return;
    let mounted = true;
    let interval: any;
    const fetchTelemetry = async () => {
      try {
        const [tel, caps] = await Promise.all([
          api.getTelemetry(selectedGpu),
          api.getCapabilities(selectedGpu),
        ]);
        if (!mounted) return;
        setTelemetry(tel);
        setCapabilities(caps);
        const entry: TelemetryPoint = { timestamp: tel.timestamp };
        entry.temperature = tel.temperatureC;
        entry.gpu_usage = tel.gpuUsagePercent;
        entry.vram_usage = tel.vramUsageMb;
        entry.core_clock = tel.coreClockMhz;
        entry.memory_clock = tel.memoryClockMhz;
        entry.power = tel.powerWatt;
        entry.fan_speed = tel.fanSpeedPercent;
        setHistory((h) => [...h.slice(-59), entry]);
      } catch {
        // silent retry
      }
    };
    fetchTelemetry();
    interval = setInterval(fetchTelemetry, 2000);
    return () => {
      mounted = false;
      clearInterval(interval);
    };
  }, [selectedGpu]);

  const handleApply = async () => {
    if (!settings || !selectedGpu) return;
    setApplying(true);
    try {
      const res: any = await api.applySettings(settings);
      if (res.success) {
        // eslint-disable-next-line no-alert
        alert(t('gpu.settings_applied'));
      } else {
        // eslint-disable-next-line no-alert
        alert(t('gpu.apply_failed') + '\n' + Object.entries(res.errors || {}).map(([k, v]) => `${k}: ${v}`).join('\n'));
      }
    } catch (e: any) {
      // eslint-disable-next-line no-alert
      alert(e.message || t('gpu.apply_failed'));
    } finally {
      setApplying(false);
    }
  };

  const handleReset = async () => {
    if (!selectedGpu) return;
    if (!window.confirm(t('gpu.reset_confirm'))) return;
    try {
      await api.resetSettings(selectedGpu);
      // eslint-disable-next-line no-alert
      alert(t('gpu.reset_done'));
    } catch (e: any) {
      // eslint-disable-next-line no-alert
      alert(e.message || t('gpu.apply_failed'));
    }
  };

  if (loading) return <Loading />;
  if (error) return <ErrorState title={t('common.error')} description={error} onRetry={load} />;
  if (gpus.length === 0) {
    return (
      <EmptyState
        title={t('gpu.no_gpu')}
        description={t('gpu.companion_not_running')}
        action={<Button onClick={load}>{t('common.loading')}</Button>}
      />
    );
  }

  const gpu = gpus.find((g) => g.id === selectedGpu)!;
  const tel = telemetry;

  return (
    <div className="space-y-6">
      <div className="flex flex-col md:flex-row md:items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold">{t('gpu.title')}</h1>
          <p className="text-muted-foreground">{t('gpu.subtitle')}</p>
        </div>
        <div className="flex gap-2">
          <Button onClick={load} disabled={applying}>
            {t('common.apply')}
          </Button>
        </div>
      </div>

      {/* Hardware detection card */}
      <Card>
        <CardHeader>
          <CardTitle>{t('gpu.hardware')}</CardTitle>
          <CardDescription>{t('gpu.detecting')}</CardDescription>
        </CardHeader>
        <CardContent className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
          <div className="bg-background/50 rounded-lg p-3">
            <div className="text-xs text-muted-foreground">{t('gpu.manufacturer')}</div>
            <div className="font-medium">{gpu.manufacturer}</div>
          </div>
          <div className="bg-background/50 rounded-lg p-3">
            <div className="text-xs text-muted-foreground">{t('gpu.model')}</div>
            <div className="font-medium truncate">{gpu.model}</div>
          </div>
          <div className="bg-background/50 rounded-lg p-3">
            <div className="text-xs text-muted-foreground">{t('gpu.driver')}</div>
            <div className="font-medium">{gpu.driverVersion}</div>
          </div>
          <div className="bg-background/50 rounded-lg p-3">
            <div className="text-xs text-muted-foreground">{t('gpu.memory')}</div>
            <div className="font-medium">{gpu.videoMemoryMb ?? 0} {t('gpu.mb')}</div>
          </div>
        </CardContent>
      </Card>

      {/* Monitoring */}
      <Card>
        <CardHeader>
          <CardTitle>{t('gpu.monitoring')}</CardTitle>
          <CardDescription>Real-time hardware readings</CardDescription>
        </CardHeader>
        <CardContent>
          <div className="grid grid-cols-2 md:grid-cols-4 gap-4 mb-6">
            {[
              { id: 'temperature', label: t('gpu.temp'), value: tel?.temperatureC, unit: t('gpu.celsius'), state: tel?.temperatureState, color: '#ef4444' },
              { id: 'gpu_usage', label: t('gpu.usage'), value: tel?.gpuUsagePercent, unit: t('gpu.percent'), state: tel?.gpuUsageState, color: '#3b82f6' },
              { id: 'vram_usage', label: t('gpu.vram'), value: tel?.vramUsageMb, unit: t('gpu.mb'), state: tel?.vramUsageState, color: '#a855f7' },
              { id: 'power', label: t('gpu.power'), value: tel?.powerWatt, unit: t('gpu.watts'), state: tel?.powerState, color: '#f97316' },
              { id: 'core_clock', label: t('gpu.core_clock'), value: tel?.coreClockMhz, unit: t('gpu.mhz'), state: tel?.coreClockState, color: '#22c55e' },
              { id: 'memory_clock', label: t('gpu.memory_clock'), value: tel?.memoryClockMhz, unit: t('gpu.mhz'), state: tel?.memoryClockState, color: '#f59e0b' },
              { id: 'fan_speed', label: t('gpu.fan'), value: tel?.fanSpeedPercent, unit: t('gpu.percent'), state: tel?.fanSpeedState, color: '#8b5cf6' },
              { id: 'voltage', label: t('gpu.voltage'), value: tel?.voltageVolt, unit: t('gpu.volts'), state: tel?.voltageState, color: '#cbd5e1' },
            ].map((m) => (
              <div key={m.id} className="bg-background/50 rounded-xl p-4">
                <div className="flex justify-between items-start mb-1">
                  <span className="text-xs text-muted-foreground">{m.label}</span>
                  <Badge variant={m.state === 'Supported' ? 'supported' : m.state === 'Unsupported' ? 'unsupported' : 'unavailable'}>
                    {m.state === 'Supported' ? t('common.available') : m.state === 'Unsupported' ? t('not_supported') : t('common.unavailable')}
                  </Badge>
                </div>
                <div className="flex items-baseline gap-1">
                  <span className="text-xl font-mono font-bold">
                    {m.value === null || m.value === undefined ? t('common.unavailable') : formatNumber(m.value)}
                  </span>
                  <span className="text-xs text-muted-foreground">{m.unit}</span>
                </div>
              </div>
            ))}
          </div>
          <div className="grid grid-cols-2 gap-6">
            <div>
              <h4 className="text-sm font-medium mb-2">{t('gpu.temp')} / {t('gpu.usage')}</h4>
              <TelemetryChart
                data={history}
                key="temperature"
                color="#ef4444"
                unit={t('gpu.celsius')}
              />
            </div>
            <div>
              <h4 className="text-sm font-medium mb-2">{t('gpu.power')} / {t('gpu.fan')}</h4>
              <TelemetryChart
                data={history}
                key="power"
                color="#f97316"
                unit={t('gpu.watts')}
              />
            </div>
          </div>
        </CardContent>
      </Card>

      {/* Controls */}
      <Card>
        <CardHeader>
          <CardTitle>{t('gpu.controls')}</CardTitle>
          <CardDescription>Adjust supported GPU settings</CardDescription>
        </CardHeader>
        <CardContent>
          {capabilities ? (
            <div className="grid gap-4">
              {capabilities.controls.map((c) => {
                if (c.state !== 'Supported') return null;
                return (
                  <div key={c.id} className="bg-background/50 rounded-xl p-4">
                    <div className="flex justify-between items-start mb-2">
                      <div>
                        <div className="text-sm font-medium">{c.displayName}</div>
                        <div className="text-xs text-muted-foreground">{c.unit}</div>
                      </div>
                      <Badge variant="supported">{t('supported')}</Badge>
                    </div>
                    <input
                      type="range"
                      min={c.min ?? 0}
                      max={c.max ?? 100}
                      step={c.step ?? 1}
                      defaultValue={c.default ?? 0}
                      className="w-full h-2 bg-secondary rounded-lg appearance-none cursor-pointer accent-primary"
                      onInput={(e) => {
                        const val = Number((e.target as HTMLInputElement).value);
                        setSettings((s) => {
                          if (!s) return s;
                          const next = { ...s };
                          switch (c.id) {
                            case 'core_clock': next.coreClockOffsetMhz = val; break;
                            case 'memory_clock': next.memoryClockOffsetMhz = val; break;
                            case 'power_limit': next.powerLimitPercent = val; break;
                            case 'temperature_limit': next.temperatureLimitC = val; break;
                            case 'fan_speed': next.fanSpeedPercent = val; break;
                            case 'voltage': next.voltageMv = val; break;
                          }
                          return next;
                        });
                      }}
                    />
                  </div>
                );
              })}
              {capabilities.controls.filter((c) => c.state !== 'Supported').map((c) => (
                <div key={c.id} className="bg-zinc-800/50 rounded-xl p-4 opacity-50">
                  <div className="flex justify-between items-start">
                    <div>
                      <div className="text-sm font-medium">{c.displayName}</div>
                      <div className="text-xs text-muted-foreground">{c.reasonUnavailable || t('not_supported')}</div>
                    </div>
                    <Badge variant="unsupported">{t('not_supported')}</Badge>
                  </div>
                </div>
              ))}
            </div>
          ) : (
            <Loading />
          )}
        </CardContent>
        <CardFooter className="flex justify-between items-center pt-4">
          <Button variant="outline" onClick={handleReset} disabled={applying}>
            {t('common.reset')}
          </Button>
          <Button onClick={handleApply} disabled={applying || !settings}>
            {applying ? t('common.loading') : t('gpu.apply_settings')}
          </Button>
        </CardFooter>
      </Card>

      {/* GPU Profiles */}
      <GpuProfiles gpuId={selectedGpu ?? ''} />
    </div>
  );
}

function EmptyState({ title, description, action }: { title: string; description: string; action: React.ReactNode }) {
  return (
    <div className="flex flex-col items-center justify-center text-center py-20">
      <p className="text-lg font-medium mb-2">{title}</p>
      <p className="text-muted-foreground mb-6">{description}</p>
      {action}
    </div>
  );
}
