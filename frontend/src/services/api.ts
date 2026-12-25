import type {
  GpuInfo,
  GpuCapabilityReport,
  GpuTelemetry,
  GpuSettings,
  ApplyResult,
  GpuProfile,
  GraphicsProfile,
  BenchmarkResult,
  BenchmarkConfiguration,
  ModelInfo,
  ComparisonDelta,
} from '@/types';

const getBaseUrl = () => {
  // In production (installed app), the frontend is served by the Companion or
  // loaded from file:// pointing at the local Companion API. In dev, use Vite proxy.
  if (typeof window !== 'undefined' && window.location.protocol === 'file:') {
    return 'http://127.0.0.1:47123';
  }
  return '';
};

async function request(path: string, opts: RequestInit = {}) {
  const base = getBaseUrl();
  const origin = base || window.location.origin;
  const makeRequest = async (retryToken: string | null) => {
    const headers = new Headers(opts.headers as HeadersInit);
    headers.set('Content-Type', 'application/json');
    if (retryToken) headers.set('X-Access-Token', retryToken);
    headers.set('Origin', origin);
    return fetch(`${base}${path}`, { ...opts, headers });
  };

  let token = localStorage.getItem('gpust:token');
  let res = await makeRequest(token);
  if (res.status === 401) {
    const tokenResponse = await fetch(`${base}/api/token`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', Origin: origin },
    });
    if (!tokenResponse.ok)
      throw new Error('Unable to authorize with the local Companion.');
    const tokenData = await tokenResponse.json();
    const issuedToken = String(tokenData.token);
    token = issuedToken;
    localStorage.setItem('gpust:token', issuedToken);
    res = await makeRequest(token);
  }
  if (res.status === 401) {
    throw new Error('Unauthorized: obtain a fresh access token.');
  }
  if (!res.ok) {
    const body = await res.text().catch(() => '');
    throw new Error(body || `Request failed: ${res.status}`);
  }
  if (res.status === 204) return null;
  return res.json();
}

export const api = {
  async health() {
    const base = getBaseUrl();
    const res = await fetch(`${base}/api/health`);
    return res.ok ? res.json() : { status: 'unknown' };
  },

  async getToken() {
    const base = getBaseUrl();
    const res = await fetch(`${base}/api/token`, { method: 'POST' });
    if (!res.ok) throw new Error('Failed to obtain access token.');
    const data = await res.json();
    localStorage.setItem('gpust:token', data.token);
    return data.token;
  },

  async detectGpus(): Promise<GpuInfo[]> {
    const data = await request('/api/gpu/detect');
    return data.gpus ?? [];
  },

  async getCapabilities(gpuId: string): Promise<GpuCapabilityReport> {
    return request(`/api/gpu/capabilities/${encodeURIComponent(gpuId)}`);
  },

  async getTelemetry(gpuId: string): Promise<GpuTelemetry> {
    return request(`/api/gpu/telemetry/${encodeURIComponent(gpuId)}`);
  },

  async applySettings(settings: GpuSettings): Promise<ApplyResult> {
    return request('/api/gpu/apply', {
      method: 'POST',
      body: JSON.stringify(settings),
    });
  },

  async resetSettings(gpuId: string): Promise<{ success: boolean; message: string }> {
    return request(`/api/gpu/reset/${encodeURIComponent(gpuId)}`, { method: 'POST' });
  },

  // GPU Profiles
  async getGpuProfiles(): Promise<GpuProfile[]> {
    return request('/api/profile');
  },
  async getGpuProfile(id: string): Promise<GpuProfile> {
    return request(`/api/profile/${encodeURIComponent(id)}`);
  },
  async createGpuProfile(body: {
    name: string;
    gpuId: string;
    settings?: GpuSettings;
    description?: string;
  }): Promise<GpuProfile> {
    return request('/api/profile', { method: 'POST', body: JSON.stringify(body) });
  },
  async updateGpuProfile(id: string, profile: GpuProfile): Promise<GpuProfile> {
    return request(`/api/profile/${encodeURIComponent(id)}`, {
      method: 'PUT',
      body: JSON.stringify(profile),
    });
  },
  async deleteGpuProfile(id: string): Promise<void> {
    return request(`/api/profile/${encodeURIComponent(id)}`, { method: 'DELETE' });
  },
  async duplicateGpuProfile(id: string, newName: string): Promise<GpuProfile> {
    return request(`/api/profile/${encodeURIComponent(id)}/duplicate`, {
      method: 'POST',
      body: JSON.stringify({ newName }),
    });
  },
  async renameGpuProfile(id: string, newName: string): Promise<GpuProfile> {
    return request(`/api/profile/${encodeURIComponent(id)}/rename`, {
      method: 'POST',
      body: JSON.stringify({ newName }),
    });
  },
  async setDefaultGpuProfile(id: string): Promise<{ success: boolean }> {
    return request(`/api/profile/${encodeURIComponent(id)}/default`, { method: 'POST' });
  },
  async validateGpuProfile(id: string): Promise<ApplyResult> {
    return request(`/api/profile/${encodeURIComponent(id)}/validate`, { method: 'POST' });
  },
  async exportGpuProfile(profile: GpuProfile): Promise<string> {
    return request('/api/profile/export', { method: 'POST', body: JSON.stringify(profile) });
  },
  async importGpuProfile(json: string): Promise<GpuProfile> {
    return request('/api/profile/import', { method: 'POST', body: JSON.stringify({ json }) });
  },

  // Graphics Profiles
  async getGraphicsProfiles(): Promise<GraphicsProfile[]> {
    return request('/api/graphics-profile');
  },
  async getGraphicsProfile(id: string): Promise<GraphicsProfile> {
    return request(`/api/graphics-profile/${encodeURIComponent(id)}`);
  },
  async createGraphicsProfile(body: {
    name: string;
    sceneId: string;
    renderingConfig?: Record<string, unknown>;
    qualityPreset?: string;
    width?: number;
    height?: number;
    description?: string;
  }): Promise<GraphicsProfile> {
    return request('/api/graphics-profile', {
      method: 'POST',
      body: JSON.stringify(body),
    });
  },
  async updateGraphicsProfile(id: string, profile: GraphicsProfile): Promise<GraphicsProfile> {
    return request(`/api/graphics-profile/${encodeURIComponent(id)}`, {
      method: 'PUT',
      body: JSON.stringify(profile),
    });
  },
  async deleteGraphicsProfile(id: string): Promise<void> {
    return request(`/api/graphics-profile/${encodeURIComponent(id)}`, { method: 'DELETE' });
  },
  async duplicateGraphicsProfile(id: string, newName: string): Promise<GraphicsProfile> {
    return request(`/api/graphics-profile/${encodeURIComponent(id)}/duplicate`, {
      method: 'POST',
      body: JSON.stringify({ newName }),
    });
  },
  async exportGraphicsProfile(profile: GraphicsProfile): Promise<string> {
    return request('/api/graphics-profile/export', {
      method: 'POST',
      body: JSON.stringify(profile),
    });
  },
  async importGraphicsProfile(json: string): Promise<GraphicsProfile> {
    return request('/api/graphics-profile/import', {
      method: 'POST',
      body: JSON.stringify({ json }),
    });
  },

  // Benchmark
  async getBenchmarkStatus(): Promise<{ running: boolean }> {
    return request('/api/benchmark/status');
  },
  async runBenchmark(config: BenchmarkConfiguration): Promise<any> {
    return request('/api/benchmark/run', {
      method: 'POST',
      body: JSON.stringify(config),
    });
  },
  async startBenchmark(config: BenchmarkConfiguration): Promise<any> {
    return request('/api/benchmark/start', {
      method: 'POST',
      body: JSON.stringify(config),
    });
  },
  async submitBenchmarkFrames(frames: Array<{ fps?: number; frameTimeMs?: number }>): Promise<any> {
    return request('/api/benchmark/frames', {
      method: 'POST',
      body: JSON.stringify({ frames }),
    });
  },
  async completeBenchmark(cancelled = false): Promise<any> {
    return request('/api/benchmark/complete', {
      method: 'POST',
      body: JSON.stringify({ cancelled }),
    });
  },
  async getBenchmarkResults(): Promise<BenchmarkResult[]> {
    return request('/api/benchmark/results');
  },
  async getBenchmarkResult(id: string): Promise<BenchmarkResult> {
    return request(`/api/benchmark/results/${encodeURIComponent(id)}`);
  },
  async deleteBenchmarkResult(id: string): Promise<void> {
    return request(`/api/benchmark/results/${encodeURIComponent(id)}`, { method: 'DELETE' });
  },
  async getBenchmarkTelemetry(id: string): Promise<any[]> {
    return request(`/api/benchmark/results/${encodeURIComponent(id)}/telemetry`);
  },
  async compareBenchmarks(ids: string[]): Promise<{
    results: BenchmarkResult[];
    comparisons: ComparisonDelta[][];
  }> {
    return request('/api/benchmark/compare', {
      method: 'POST',
      body: JSON.stringify({ ids }),
    });
  },

  // Models
  async getModels(): Promise<ModelInfo[]> {
    const base = getBaseUrl();
    const models = await request('/api/model');
    return (models as ModelInfo[]).map((model) =>
      model.filePath?.startsWith('/')
        ? { ...model, filePath: `${base}${model.filePath}` }
        : model
    );
  },
  async getModel(id: string): Promise<ModelInfo> {
    return request(`/api/model/${encodeURIComponent(id)}`);
  },
  async addModel(model: ModelInfo): Promise<ModelInfo> {
    return request('/api/model', { method: 'POST', body: JSON.stringify(model) });
  },
  async uploadModel(file: File): Promise<ModelInfo> {
    const base = getBaseUrl();
    const token = localStorage.getItem('gpust:token');
    const form = new FormData();
    form.append('file', file);
    const headers = new Headers();
    if (token) headers.set('X-Access-Token', token);
    headers.set('Origin', base || window.location.origin);
    const res = await fetch(`${base}/api/model/upload`, {
      method: 'POST',
      headers,
      body: form,
    });
    if (!res.ok) {
      const body = await res.text().catch(() => '');
      throw new Error(body || `Model upload failed: ${res.status}`);
    }
    const model = await res.json();
    if (model.filePath?.startsWith('/')) model.filePath = `${base}${model.filePath}`;
    return model;
  },
  async uploadModelFiles(files: File[]): Promise<ModelInfo> {
    const base = getBaseUrl();
    const token = localStorage.getItem('gpust:token');
    const form = new FormData();
    files.forEach((file) => form.append('files', file));
    const headers = new Headers();
    if (token) headers.set('X-Access-Token', token);
    headers.set('Origin', base || window.location.origin);
    const res = await fetch(`${base}/api/model/upload-files`, {
      method: 'POST',
      headers,
      body: form,
    });
    if (!res.ok) {
      const body = await res.text().catch(() => '');
      throw new Error(body || `Model upload failed: ${res.status}`);
    }
    const model = await res.json();
    if (model.filePath?.startsWith('/')) model.filePath = `${base}${model.filePath}`;
    return model;
  },
  async updateModel(id: string, model: ModelInfo): Promise<ModelInfo> {
    return request(`/api/model/${encodeURIComponent(id)}`, {
      method: 'PUT',
      body: JSON.stringify(model),
    });
  },
  async deleteModel(id: string): Promise<void> {
    return request(`/api/model/${encodeURIComponent(id)}`, { method: 'DELETE' });
  },

  // Settings
  async getSettings(): Promise<Record<string, string>> {
    return request('/api/settings');
  },
  async getSetting(key: string): Promise<{ key: string; value: string }> {
    return request(`/api/settings/${encodeURIComponent(key)}`);
  },
  async setSetting(key: string, value: string): Promise<{ key: string; value: string }> {
    return request(`/api/settings/${encodeURIComponent(key)}`, {
      method: 'POST',
      body: JSON.stringify({ value }),
    });
  },
};
