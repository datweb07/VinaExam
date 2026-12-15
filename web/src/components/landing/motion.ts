export const LANDING_EASE = [0.22, 1, 0.36, 1] as const;

export const LANDING_DURATION = {
  fast: 0.22,
  base: 0.42,
  slow: 0.56,
} as const;

export const LANDING_VIEWPORT = {
  once: true,
  amount: 0.18,
} as const;

export const LANDING_SPRING = {
  soft: { stiffness: 120, damping: 24, mass: 0.8 },
  crisp: { stiffness: 220, damping: 26, mass: 0.6 },
} as const;
