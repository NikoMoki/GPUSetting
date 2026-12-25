export const DEFAULT_QUALITY_PRESETS = ['Low', 'Medium', 'High', 'Ultra'] as const;
export type QualityPreset = (typeof DEFAULT_QUALITY_PRESETS)[number];

export const GRAPHICS_OPTIONS = [
  { id: 'textures', label: 'Textures' },
  { id: 'shadows', label: 'Shadows' },
  { id: 'reflections', label: 'Reflections' },
  { id: 'ao', label: 'Ambient Occlusion' },
  { id: 'aa', label: 'Anti-Aliasing' },
  { id: 'raytracing', label: 'Ray Tracing' },
  { id: 'gi', label: 'Global Illumination' },
  { id: 'volumetric', label: 'Volumetric Lighting' },
  { id: 'postProcessing', label: 'Post Processing' },
  { id: 'anisotropic', label: 'Anisotropic Filtering' },
] as const;

export const BUILTIN_SCENES = [
  { id: 'cube', label: 'Simple Cube', description: 'Basic geometry test scene' },
  { id: 'suzanne', label: 'Suzanne', description: 'Classic 3D test model' },
  { id: 'city', label: 'Low-Poly City', description: 'Urban environment test' },
] as const;
