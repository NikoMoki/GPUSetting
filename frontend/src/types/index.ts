// Shared types for the GPUSetting frontend.

export type Language = 'en' | 'de' | 'ru';

export type GpuManufacturer = 'Unknown' | 'NVIDIA' | 'AMD' | 'Intel';
export type RendererIdentityStatus = 'VerifiedMatch' | 'PossibleMatch' | 'Mismatch' | 'Unknown';

export type CapabilityState =
  | 'Supported'
  | 'Unsupported'
  | 'Unavailable'
  | 'TemporarilyUnavailable';

export interface ControlCapability {
  id: string;
  displayName: string;
  unit: string;
  state: CapabilityState;
  min?: number;
  max?: number;
  step?: number;
  default?: number;
  current?: number;
  reasonUnavailable?: string;
  isReadOnly?: boolean;
}

export interface MonitorCapability {
  id: string;
  displayName: string;
  unit: string;
  state: CapabilityState;
  current?: number;
  reasonUnavailable?: string;
}

export interface GpuCapabilityReport {
  gpuId: string;
  controls: ControlCapability[];
  monitors: MonitorCapability[];
}

export interface GpuInfo {
  id: string;
  manufacturer: GpuManufacturer;
  model: string;
  driverVersion: string;
  pnpDeviceId?: string;
  videoMemoryMb?: number;
  busType?: string;
  detectedAt: string;
  capabilities: Record<string, boolean>;
}

export interface GpuTelemetry {
  gpuId: string;
  timestamp: string;
  isAvailable: boolean;
  temperatureC?: number;
  temperatureState: CapabilityState;
  gpuUsagePercent?: number;
  gpuUsageState: CapabilityState;
  vramUsageMb?: number;
  vramTotalMb?: number;
  vramUsageState: CapabilityState;
  coreClockMhz?: number;
  memoryClockMhz?: number;
  coreClockState: CapabilityState;
  memoryClockState: CapabilityState;
  powerWatt?: number;
  powerState: CapabilityState;
  fanSpeedPercent?: number;
  fanSpeedRpm?: number;
  fanSpeedState: CapabilityState;
  voltageVolt?: number;
  voltageState: CapabilityState;
}

export interface GpuSettings {
  gpuId: string;
  coreClockOffsetMhz?: number;
  coreClockState: CapabilityState;
  memoryClockOffsetMhz?: number;
  memoryClockState: CapabilityState;
  powerLimitPercent?: number;
  powerLimitState: CapabilityState;
  temperatureLimitC?: number;
  temperatureLimitState: CapabilityState;
  fanSpeedPercent?: number;
  fanSpeedState: CapabilityState;
  voltageMv?: number;
  voltageState: CapabilityState;
  extras: Record<string, unknown>;
}

export interface ApplyResult {
  success: boolean;
  message: string;
  unsupportedSettings: Record<string, string>;
  errors: Record<string, string>;
}

export interface GpuProfile {
  id: string;
  name: string;
  description?: string;
  gpuId: string;
  settings: GpuSettings;
  createdAt: string;
  modifiedAt: string;
  isDefault: boolean;
}

export interface GraphicsProfile {
  id: string;
  name: string;
  description?: string;
  sceneId: string;
  qualityPreset: string;
  resolutionWidth: number;
  resolutionHeight: number;
  renderingConfig: Record<string, unknown>;
  createdAt: string;
  modifiedAt: string;
}

export interface BenchmarkResult {
  id: string;
  name: string;
  mode: string;
  gpuId: string;
  modelId?: string;
  gpuInfo?: GpuInfo;
  sceneId: string;
  qualityPreset: string;
  resolutionWidth: number;
  resolutionHeight: number;
  durationSeconds: number;
  averageFps?: number;
  minFps?: number;
  maxFps?: number;
  averageFrameTimeMs?: number;
  avgGpuUsagePercent?: number;
  avgVramUsageMb?: number;
  avgTemperatureC?: number;
  avgCoreClockMhz?: number;
  avgMemoryClockMhz?: number;
  avgPowerWatt?: number;
  avgFanSpeedPercent?: number;
  startedAt: string;
  completedAt?: string;
  completed: boolean;
  errorMessage?: string;
  configurationSnapshot: Record<string, string>;
}

export interface BenchmarkTelemetrySample {
  benchmarkId: string;
  timestamp: string;
  fps?: number;
  frameTimeMs?: number;
  gpuUsagePercent?: number;
  vramUsageMb?: number;
  temperatureC?: number;
  coreClockMhz?: number;
  powerWatt?: number;
}

export interface ModelInfo {
  id: string;
  name: string;
  filePath: string;
  format: string;
  fileSizeBytes: number;
  hasTextures: boolean;
  importedAt: string;
  previewImagePath?: string;
}

export interface ComparisonDelta {
  label: string;
  a?: number;
  b?: number;
  absoluteDifference?: number;
  percentDifference?: number;
  units?: string;
}

export interface BenchmarkComparisonResponse {
  results: BenchmarkResult[];
  comparisons: ComparisonDelta[][];
  compatibility: string[][];
}

export interface BenchmarkConfiguration {
  name: string;
  mode: 'Standard' | 'Custom';
  sceneId: string;
  modelId?: string;
  qualityPreset: string;
  resolutionWidth: number;
  resolutionHeight: number;
  durationSeconds: number;
  warmupSeconds: number;
  renderingOptions: Record<string, unknown>;
  gpuId: string;
}
