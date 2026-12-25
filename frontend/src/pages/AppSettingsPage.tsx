import { useState, useEffect } from 'react';
import { t, setLanguage, getLanguage } from '@/i18n';
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { api } from '@/services/api';
import type { Language } from '@/i18n';

function cn(...classes: unknown[]): string {
  return classes.filter(Boolean).join(' ');
}

export function AppSettingsPage() {
  const [lang, setLangState] = useState<Language>(getLanguage());
  const [companionStatus, setCompanionStatus] = useState<'running' | 'stopped' | 'unknown'>('unknown');

  useEffect(() => {
    api.health().then((d: any) => {
      setCompanionStatus(d.status === 'ok' ? 'running' : 'stopped');
    }).catch(() => setCompanionStatus('stopped'));
  }, []);

  const handleLanguageChange = (l: Language) => {
    setLangState(l);
    setLanguage(l);
    api.setSetting('language', l).catch(() => {});
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold">{t('settings.title')}</h1>
        <p className="text-muted-foreground">{t('settings.subtitle')}</p>
      </div>

      <div className="grid gap-6">
        {/* Language */}
        <Card className="lg:col-span-3">
          <CardHeader>
            <CardTitle>{t('settings.language')}</CardTitle>
            <CardDescription>Interface language</CardDescription>
          </CardHeader>
          <CardContent className="flex gap-2">
            {(['en', 'de', 'ru'] as Language[]).map((l) => (
              <button
                key={l}
                onClick={() => handleLanguageChange(l)}
                className={cn(
                  'px-4 py-2 rounded-lg text-sm font-medium transition-colors border',
                  lang === l
                    ? 'bg-primary text-primary-foreground border-primary'
                    : 'bg-secondary text-muted-foreground border-secondary hover:text-foreground'
                )}
              >
                {l === 'en' ? t('english') : l === 'de' ? t('german') : t('russian')}
              </button>
            ))}
          </CardContent>
        </Card>

        {/* Companion status */}
        <Card className="lg:col-span-3">
          <CardHeader>
            <CardTitle>{t('settings.companion')}</CardTitle>
            <CardDescription>Local GPU Companion connection</CardDescription>
          </CardHeader>
          <CardContent className="flex items-center justify-between">
            <div>
              <div className="text-sm font-medium">GPUSetting Companion</div>
              <div className="text-xs text-muted-foreground">Local API on 127.0.0.1:47123</div>
            </div>
            <Badge variant={companionStatus === 'running' ? 'supported' : 'unsupported'}>
              {companionStatus === 'running' ? t('nav.companion_running') : t('nav.companion_stopped')}
            </Badge>
          </CardContent>
        </Card>

        {/* Model Manager */}
        <Card className="lg:col-span-3">
          <CardHeader>
            <CardTitle>{t('settings.model_manager')}</CardTitle>
            <CardDescription>Imported 3D models</CardDescription>
          </CardHeader>
          <CardContent>
            <Button variant="outline" onClick={() => {}} className="w-full">
              {t('settings.import_model')}
            </Button>
          </CardContent>
        </Card>

        {/* About */}
        <Card className="lg:col-span-3">
          <CardHeader>
            <CardTitle>{t('settings.about')}</CardTitle>
          </CardHeader>
          <CardContent className="space-y-2">
            <div className="flex justify-between text-sm">
              <span>{t('app.name')}</span>
              <span className="text-muted-foreground">1.0.0</span>
            </div>
            <div className="flex justify-between text-sm">
              <span>{t('settings.version')}</span>
              <span className="text-muted-foreground">1.0.0</span>
            </div>
            <div className="flex justify-between text-sm">
              <span>{t('settings.dark_theme')}</span>
              <span className="text-muted-foreground">Dark (default)</span>
            </div>
          </CardContent>
        </Card>

        {/* Import/Export */}
        <Card className="lg:col-span-3">
          <CardHeader>
            <CardTitle>{t('settings.import_export')}</CardTitle>
          </CardHeader>
          <CardContent className="space-y-2">
            <Button variant="outline" onClick={() => {}} className="w-full">
              Export all data
            </Button>
            <Button variant="outline" onClick={() => {}} className="w-full">
              Import data
            </Button>
          </CardContent>
        </Card>

        {/* Benchmark history */}
        <Card className="lg:col-span-3">
          <CardHeader>
            <CardTitle>{t('settings.benchmark_history')}</CardTitle>
          </CardHeader>
          <CardContent className="space-y-2">
            <Button variant="outline" onClick={() => {}} className="w-full">
              View history
            </Button>
            <Button variant="outline" onClick={() => {}} className="w-full">
              Clear history
            </Button>
          </CardContent>
        </Card>
      </div>
    </div>
  );
}
