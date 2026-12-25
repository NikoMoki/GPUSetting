import { useState, useEffect } from 'react';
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
import { Input } from '@/components/ui/input';
import { api } from '@/services/api';
import type { GpuProfile } from '@/types';
import { Plus, Save, Copy, Trash2, RefreshCw } from 'lucide-react';

export function GpuProfiles({ gpuId }: { gpuId: string }) {
  const [profiles, setProfiles] = useState<GpuProfile[]>([]);
  const [loading, setLoading] = useState(true);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [editName, setEditName] = useState('');
  const [creating, setCreating] = useState(false);
  const [newName, setNewName] = useState('');

  useEffect(() => {
    setLoading(true);
    api.getGpuProfiles()
      .then((data) => setProfiles(data.filter((p) => p.gpuId === gpuId)))
      .catch(() => {})
      .finally(() => setLoading(false));
  }, [gpuId]);

  const handleCreate = async () => {
    if (!newName.trim()) return;
    setCreating(true);
    try {
      const p = await api.createGpuProfile({ name: newName.trim(), gpuId });
      setProfiles([...profiles, p]);
      setNewName('');
      setCreating(false);
    } catch {
      setCreating(false);
    }
  };

  const handleRename = async (id: string) => {
    if (!editName.trim()) return;
    try {
      const p = await api.renameGpuProfile(id, editName.trim());
      setProfiles(profiles.map((x) => (x.id === id ? p : x)));
      setEditingId(null);
      setEditName('');
    } catch {
      // ignore
    }
  };

  const handleDelete = async (id: string) => {
    if (!window.confirm(t('gpu.profile_delete_confirm'))) return;
    try {
      await api.deleteGpuProfile(id);
      setProfiles(profiles.filter((x) => x.id !== id));
    } catch {
      // ignore
    }
  };

  const handleApply = async (id: string) => {
    const p = profiles.find((x) => x.id === id);
    if (!p) return;
    try {
      const res: any = await api.applySettings(p.settings);
      // eslint-disable-next-line no-alert
      alert(res.success ? t('gpu.profile_applied') : t('gpu.apply_failed'));
    } catch (e: any) {
      // eslint-disable-next-line no-alert
      alert(e.message || t('gpu.apply_failed'));
    }
  };

  if (loading) return <div className="h-24 flex items-center justify-center">Loading profiles…</div>;

  return (
    <Card>
      <CardHeader className="flex flex-row items-center justify-between">
        <div>
          <CardTitle>{t('gpu.profiles')}</CardTitle>
          <CardDescription>Saved GPU configuration profiles</CardDescription>
        </div>
        <div className="flex gap-2">
          {creating ? (
            <div className="flex items-center gap-2">
              <Input
                value={newName}
                onChange={(e) => setNewName(e.target.value)}
                placeholder={t('gpu.profile_create')}
                className="w-48"
              />
              <Button size="sm" onClick={handleCreate}>
                <Save className="h-4 w-4" />
              </Button>
            </div>
          ) : (
            <Button size="sm" onClick={() => setCreating(true)}>
              <Plus className="h-4 w-4" /> {t('common.create')}
            </Button>
          )}
        </div>
      </CardHeader>
      <CardContent>
        {profiles.length === 0 ? (
          <div className="text-muted-foreground text-sm text-center py-8">
            No profiles yet. Create one to save your GPU settings.
          </div>
        ) : (
          <div className="divide-y divide-border">
            {profiles.map((p) => (
              <div key={p.id} className="p-4 flex items-center justify-between group hover:bg-accent/50">
                <div className="flex items-center gap-3 flex-1 min-w-0">
                  {editingId === p.id ? (
                    <Input
                      value={editName}
                      onChange={(e) => setEditName(e.target.value)}
                      onBlur={() => handleRename(p.id)}
                      onKeyDown={(e) => e.key === 'Enter' && handleRename(p.id)}
                      className="w-48"
                      autoFocus
                    />
                  ) : (
                    <div className="font-medium truncate">{p.name}</div>
                  )}
                  <div className="text-xs text-muted-foreground truncate">
                    {p.settings.coreClockOffsetMhz != null &&
                      `Core: ${p.settings.coreClockOffsetMhz}MHz`}
                  </div>
                </div>
                <div className="flex items-center gap-2">
                  <Badge variant="secondary">
                    {p.isDefault ? 'Default' : 'Custom'}
                  </Badge>
                  <Button
                    size="icon"
                    variant="ghost"
                    onClick={() => handleApply(p.id)}
                    title={t('gpu.profile_applied')}
                  >
                    <RefreshCw className="h-4 w-4" />
                  </Button>
                  {editingId === p.id ? (
                    <Button size="icon" variant="ghost" onClick={() => setEditingId(null)}>
                      <Copy className="h-4 w-4" />
                    </Button>
                  ) : (
                    <Button size="icon" variant="ghost" onClick={() => setEditingId(p.id)}>
                      <Copy className="h-4 w-4" />
                    </Button>
                  )}
                  <Button
                    size="icon"
                    variant="destructive"
                    onClick={() => handleDelete(p.id)}
                  >
                    <Trash2 className="h-4 w-4" />
                  </Button>
                </div>
              </div>
            ))}
          </div>
        )}
      </CardContent>
    </Card>
  );
}
