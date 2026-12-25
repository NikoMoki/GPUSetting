import { useCallback, useState, useEffect } from 'react';
import { t } from '@/i18n';
import { api } from '@/services/api';
import {
  Card,
  CardContent,
  CardFooter,
  CardHeader,
  CardTitle,
} from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Loading } from '@/components/ui/loading';
import { ErrorState } from '@/components/ui/error';
import type { BenchmarkComparisonResponse, BenchmarkResult } from '@/types';

const compatibilityTranslationKeys: Record<string, string> = {
  'Measurement category differs or is unknown.': 'comparison.compat_measurement',
  'Scenes differ.': 'comparison.compat_scene',
  'Actual render resolutions differ or are missing.': 'comparison.compat_resolution',
  'Device pixel ratios differ or are missing.': 'comparison.compat_pixel_ratio',
  'Quality presets differ.': 'comparison.compat_quality',
  'Rendering options differ.': 'comparison.compat_options',
  'Runs used different GPUs; this is a cross-GPU comparison.': 'comparison.compat_gpu',
};

export function ComparisonPage() {
  const [results, setResults] = useState<BenchmarkResult[]>([]);
  const [loading, setLoading] = useState(true);
  const [selected, setSelected] = useState<string[]>([]);
  const [comparison, setComparison] = useState<BenchmarkComparisonResponse | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadResults = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      setResults(await api.getBenchmarkResults());
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : t('common.error'));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadResults();
  }, [loadResults]);

  const toggle = (id: string) => {
    setSelected((s) => (s.includes(id) ? s.filter((x) => x !== id) : [...s, id]));
  };

  const handleCompare = async () => {
    if (selected.length < 2) {
      setError('Select at least two results to compare.');
      return;
    }
    setError(null);
    try {
      const data = await api.compareBenchmarks(selected);
      setComparison(data);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : t('common.error'));
    }
  };

  if (loading) return <Loading />;
  if (error) return <ErrorState title={t('common.error')} description={error} onRetry={() => void loadResults()} />;

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold">{t('comparison.title')}</h1>
        <p className="text-muted-foreground">{t('comparison.subtitle')}</p>
      </div>

      <div className="grid gap-6">
        <div className="lg:col-span-2">
          <Card>
            <CardHeader>
              <CardTitle>{t('comparison.benchmark_results')}</CardTitle>
            </CardHeader>
            <CardContent>
              {results.length === 0 ? (
                <div className="text-muted-foreground text-center py-8">No benchmark results.</div>
              ) : (
                <div className="overflow-x-auto">
                  <table className="w-full text-sm">
                    <thead>
                      <tr className="text-left border-b border-border">
                        <th className="w-8"></th>
                        <th>{t('benchmark.name')}</th>
                        <th>{t('benchmark.gpu')}</th>
                        <th>{t('benchmark.scene')}</th>
                        <th>{t('benchmark.avg_fps')}</th>
                        <th>{t('benchmark.temperature')}</th>
                      </tr>
                    </thead>
                    <tbody>
                      {results.map((r) => (
                        <tr key={r.id} className="border-b border-border hover:bg-accent/50 group cursor-pointer">
                          <td>
                            <input
                              type="checkbox"
                              checked={selected.includes(r.id)}
                              onChange={() => toggle(r.id)}
                              className="rounded text-primary"
                            />
                          </td>
                          <td className="font-medium truncate max-w-xs">{r.name}</td>
                          <td className="text-muted-foreground">{r.gpuInfo?.model || r.gpuId}</td>
                          <td className="text-muted-foreground">{r.sceneId}</td>
                          <td className="font-mono">{r.averageFps ?? t('benchmark.unavailable')}</td>
                          <td className="font-mono">{r.avgTemperatureC ?? t('benchmark.unavailable')}°C</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </CardContent>
            <CardFooter className="pt-4">
              <Button
                onClick={handleCompare}
                disabled={selected.length < 2}
                className="w-full"
              >
                {t('benchmark.compare')} ({selected.length})
              </Button>
            </CardFooter>
          </Card>
        </div>

        {comparison && (
          <div className="lg:col-span-1">
            <Card>
              <CardHeader>
                <CardTitle>Comparison results</CardTitle>
              </CardHeader>
              <CardContent className="space-y-3">
                {comparison.comparisons.flat().map((d, i) => (
                  <div key={i} className="border rounded-lg p-3 bg-background/50">
                    <div className="text-xs font-medium mb-1">{d.label}</div>
                    <div className="flex justify-between text-sm">
                      <span className="text-muted-foreground">{d.a ?? t('benchmark.unavailable')} {d.units}</span>
                      <span className="text-muted-foreground">{d.b ?? t('benchmark.unavailable')} {d.units}</span>
                    </div>
                    {d.absoluteDifference != null && (
                      <div className="text-xs mt-1">
                        Diff: {d.absoluteDifference >= 0 ? '+' : ''}{d.absoluteDifference.toFixed(2)} {d.units}
                        {d.percentDifference != null && (
                          <span className="ml-2">({d.percentDifference >= 0 ? '+' : ''}{d.percentDifference.toFixed(1)}%)</span>
                        )}
                      </div>
                    )}
                  </div>
                ))}
                {comparison.compatibility.some((warnings) => warnings.length > 0) ? (
                  comparison.compatibility.map((warnings, index) => warnings.length > 0 && (
                    <div key={index} className="space-y-1">
                      {warnings.map((warning) => (
                        <Badge key={warning} variant="secondary">
                          {t(compatibilityTranslationKeys[warning] ?? warning)}
                        </Badge>
                      ))}
                    </div>
                  ))
                ) : (
                  <Badge variant="secondary">{t('comparison.matching_renderer_settings')}</Badge>
                )}
              </CardContent>
            </Card>
          </div>
        )}
      </div>
    </div>
  );
}
