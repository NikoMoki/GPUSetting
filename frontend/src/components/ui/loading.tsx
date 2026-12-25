import * as React from 'react';
import { cn } from '@/lib/utils';

export function Loading({ className }: { className?: string }) {
  return (
    <div
      className={cn('flex h-full w-full flex-col items-center justify-center gap-2', className)}
      role="status"
      aria-label="Loading"
    >
      <svg
        className="animate-spin h-6 w-6 text-primary"
        xmlns="http://www.w3.org/2000/svg"
        fill="none"
        viewBox="0 0 24 24"
        aria-hidden="true"
      >
        <circle
          className="opacity-25"
          cx="12"
          cy="12"
          r="10"
          stroke="currentColor"
          strokeWidth="4"
        ></circle>
        <path
          className="opacity-75"
          fill="currentColor"
          d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4zm2 5.291A7.962 7.962 0 014 12H0c0 3.042 1.135 5.824 3 7.938l3-2.647z"
        ></path>
      </svg>
      <p className="text-sm text-muted-foreground">Loading…</p>
    </div>
  );
}

export function EmptyState({
  title,
  description,
  action,
}: {
  title: string;
  description: string;
  action?: React.ReactNode;
}) {
  return (
    <div className="flex flex-col items-center justify-center text-center py-12">
      <p className="text-sm text-muted-foreground mb-4">{title}</p>
      <p className="text-sm text-muted-foreground mb-6 max-w-xs">{description}</p>
      {action}
    </div>
  );
}
