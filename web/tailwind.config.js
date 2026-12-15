/** @type {import('tailwindcss').Config} */
export default {
  darkMode: 'class',
  content: ['./index.html', './src/**/*.{ts,tsx}'],
  theme: {
    extend: {
      fontFamily: {
        sans: ['Inter', 'system-ui', '-apple-system', 'BlinkMacSystemFont', 'Segoe UI', 'Roboto', 'sans-serif'],
      },
      fontSize: {
        'ds-xs': ['12px', { lineHeight: '1.45' }],
        'ds-sm': ['14px', { lineHeight: '1.5' }],
        'ds-base': ['16px', { lineHeight: '1.55' }],
        'ds-lg': ['20px', { lineHeight: '1.4' }],
        'ds-xl': ['24px', { lineHeight: '1.3' }],
        'ds-2xl': ['32px', { lineHeight: '1.2' }],
      },
      colors: {
        bg: 'var(--bg)',
        surface: 'var(--surface)',
        'surface-hover': 'var(--surface-hover)',
        border: 'var(--border)',
        'border-subtle': 'var(--border-subtle)',
        'border-strong': 'var(--border-strong)',
        fg: 'var(--text)',
        'fg-secondary': 'var(--text-secondary)',
        'fg-disabled': 'var(--text-disabled)',
        primary: {
          DEFAULT: 'var(--primary)',
          hover: 'var(--primary-hover)',
          fg: 'var(--primary-fg)',
        },
        accent: {
          DEFAULT: 'var(--accent)',
          hover: 'var(--accent-hover)',
          bg: 'var(--accent-bg)',
          solid: 'var(--accent-solid)',
          'solid-hover': 'var(--accent-solid-hover)',
          'solid-fg': 'var(--accent-solid-fg)',
        },
        success: {
          DEFAULT: 'var(--success)',
          bg: 'var(--success-bg)',
        },
        warning: {
          DEFAULT: 'var(--warning)',
          bg: 'var(--warning-bg)',
        },
        danger: {
          DEFAULT: 'var(--danger)',
          bg: 'var(--danger-bg)',
          fg: 'var(--danger-fg)',
        },
        info: {
          DEFAULT: 'var(--info)',
          bg: 'var(--info-bg)',
        },
        neon: 'var(--neon)',
        'neon-ink': 'var(--neon-ink)',
      },
      borderRadius: {
        card: 'var(--radius-card)',
        control: 'var(--radius-control)',
        pill: 'var(--radius-pill)',
      },
      boxShadow: {
        popover: 'var(--shadow-popover)',
        dialog: 'var(--shadow-dialog)',
      },
    },
  },
  plugins: [],
};
