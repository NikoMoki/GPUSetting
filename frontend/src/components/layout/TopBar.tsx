import { Menu, Bell, RefreshCw } from 'lucide-react';
import { t } from '@/i18n';

export function TopBar({
  onToggle,
  companionStatus,
}: {
  onToggle: () => void;
  companionStatus: string;
}) {
  return (
    <header className="h-14 border-b border-border bg-background/80 backdrop-blur flex items-center justify-between px-4 shrink-0 z-40">
      <div className="flex items-center gap-4">
        <button
          onClick={onToggle}
          className="rounded-md p-2 text-muted-foreground hover:bg-secondary hover:text-foreground transition-colors"
          aria-label="Toggle sidebar"
        >
          <Menu className="h-5 w-5" />
        </button>
        <div className="hidden md:flex items-center gap-1 text-xs text-muted-foreground">
          <span className="flex items-center gap-1">
            <span className="h-1.5 w-1.5 rounded-full" />
            {companionStatus === 'running' ? t('nav.companion_running') : t('nav.companion_stopped')}
          </span>
        </div>
      </div>

      <div className="flex items-center gap-3">
        <button
          className="rounded-md p-2 text-muted-foreground hover:bg-secondary hover:text-foreground transition-colors hidden sm:flex"
          aria-label="Refresh"
        >
          <RefreshCw className="h-4 w-4" />
        </button>
        <button className="rounded-md p-2 text-muted-foreground hover:bg-secondary hover:text-foreground transition-colors">
          <Bell className="h-5 w-5" />
        </button>
      </div>
    </header>
  );
}
