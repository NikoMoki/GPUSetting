import { NavLink } from 'react-router-dom';
import {
  Monitor,
  Settings,
  BarChart3,
} from 'lucide-react';
import { useState } from 'react';
import { t, setLanguage, getLanguage } from '@/i18n';
import { Badge } from '@/components/ui/badge';

type Language = 'en' | 'de' | 'ru';

const navItems = [
  { path: '/gpu', label: 'nav.gpu_settings', icon: BarChart3 },
  { path: '/testing', label: 'nav.testing', icon: Monitor },
  { path: '/settings', label: 'nav.settings', icon: Settings },
] as const;

export function Sidebar({ companionStatus }: { companionStatus: string }) {
  const [open, setOpen] = useState(true);
  const lang = getLanguage();

  return (
    <aside
      className={cn(
        'fixed left-0 top-0 bottom-0 z-50 flex flex-col border-r border-border bg-secondary/50 backdrop-blur transition-all duration-300',
        open ? 'w-64' : 'w-16'
      )}
    >
      <div className="flex items-center justify-between h-14 px-4 shrink-0 border-b border-border">
        <div className="flex items-center gap-2 min-w-0">
          <div className="h-8 w-8 rounded-lg bg-primary flex items-center justify-center text-primary-foreground text-sm font-bold">
            G
          </div>
          {open && (
            <span className="font-bold text-xl tracking-tight">GPUSetting</span>
          )}
        </div>
        <button
          onClick={() => setOpen((o) => !o)}
          className="p-2 text-muted-foreground hover:text-foreground transition-colors"
          aria-label="Toggle navigation"
        >
          {open ? (
            <span className="sr-only">Close navigation</span>
          ) : (
            <span className="sr-only">Open navigation</span>
          )}
        </button>
      </div>

      <nav className="flex-1 overflow-y-auto p-3 space-y-1">
        {navItems.map((item) => {
          const Icon = item.icon;
          return (
            <NavLink
              key={item.path}
              to={item.path}
              className={({ isActive }) =>
                cn(
                  'flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm transition-colors',
                  isActive
                    ? 'bg-primary/10 text-primary border-r-2 border-primary'
                    : 'text-muted-foreground hover:bg-secondary hover:text-foreground'
                )
              }
            >
              <Icon className="h-5 w-5 shrink-0" />
              {open && <span>{t(item.label)}</span>}
            </NavLink>
          );
        })}
      </nav>

      <div className="p-3 border-t border-border">
        <div className="flex items-center gap-3 px-2 mb-3">
          <div className="h-2 w-2 rounded-full" />
          <div className="flex-1 min-w-0">
            <div className="text-xs font-medium">{t('nav.companion_status')}</div>
            <div className="text-xs text-muted-foreground truncate">
              {companionStatus === 'running'
                ? t('nav.companion_running')
                : companionStatus === 'stopped'
                ? t('nav.companion_stopped')
                : t('nav.companion_unknown')}
            </div>
          </div>
          <Badge variant={companionStatus === 'running' ? 'supported' : 'unsupported'}>
            {companionStatus === 'running' ? t('common.available') : t('common.unavailable')}
          </Badge>
        </div>

        <div className="space-y-1 px-2">
          <label className="text-xs font-medium mb-1 block">{t('common.language')}</label>
          <div className="flex gap-1">
            {(['en', 'de', 'ru'] as Language[]).map((l) => (
              <button
                key={l}
                onClick={() => setLanguage(l)}
                className={cn(
                  'flex-1 py-1.5 rounded text-xs transition-colors',
                  lang === l
                    ? 'bg-primary text-primary-foreground'
                    : 'bg-secondary text-muted-foreground hover:text-foreground'
                )}
              >
                {l === 'en' ? t('english') : l === 'de' ? t('german') : t('russian')}
              </button>
            ))}
          </div>
        </div>
      </div>
    </aside>
  );
}

function cn(...classes: unknown[]): string {
  return classes.filter(Boolean).join(' ');
}
