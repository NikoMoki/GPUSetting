import * as React from 'react';
import { AlertTriangle, Info, HelpCircle, X } from 'lucide-react';
import { cn } from '@/lib/utils';

type Variant = 'error' | 'warning' | 'info';

const icons: Record<Variant, React.ElementType> = {
  error: AlertTriangle,
  warning: AlertTriangle,
  info: Info,
};

const colors: Record<Variant, string> = {
  error: 'text-destructive border-destructive/50 bg-destructive/5',
  warning: 'text-amber-500 border-amber-500/50 bg-amber-500/5',
  info: 'text-primary border-primary/50 bg-primary/5',
};

export function ErrorState({
  title,
  description,
  onRetry,
  variant = 'error',
  className,
}: {
  title: string;
  description?: string;
  onRetry?: () => void;
  variant?: Variant;
  className?: string;
}) {
  const Icon = icons[variant];
  return (
    <div className={cn('rounded-lg border p-4 flex items-start gap-3', colors[variant], className)}>
      <Icon className="h-5 w-5 flex-shrink-0 mt-0.5" />
      <div>
        <h3 className="font-medium">{title}</h3>
        {description && <p className="text-sm text-muted-foreground mt-1">{description}</p>}
      </div>
      {onRetry && (
        <button
          onClick={onRetry}
          className="mt-3 text-xs underline text-primary hover:text-primary/90"
        >
          Retry
        </button>
      )}
    </div>
  );
}

export function TooltipTrigger({
  children,
  label,
}: {
  children: React.ReactNode;
  label: string;
}) {
  return (
    <span className="relative inline-block" data-tip={label}>
      {children}
      <span className="absolute -top-8 left-1/2 -translate-x-1/2 z-50 hidden group-focus:inline-block inline-block px-2 py-1 text-xs text-white bg-zinc-900 rounded whitespace-nowrap opacity-0 group-focus:opacity-100 transition-opacity pointer-events-none">
        {label}
      </span>
    </span>
  );
}

export function HelpTooltip({ label }: { label: string }) {
  return (
    <TooltipTrigger label={label}>
      <HelpCircle className="h-3 w-3 text-muted-foreground cursor-help opacity-60" />
    </TooltipTrigger>
  );
}

export function CloseButton({ onClick }: { onClick: () => void }) {
  return (
    <button
      onClick={onClick}
      className="rounded-sm p-1.5 text-muted-foreground hover:bg-accent hover:text-accent-foreground transition-colors"
      aria-label="Close"
    >
      <X className="h-4 w-4" />
    </button>
  );
}
