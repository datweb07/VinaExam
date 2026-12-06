import { clsx, type ClassValue } from 'clsx';
import { extendTailwindMerge } from 'tailwind-merge';

const customTwMerge = extendTailwindMerge({
  extend: {
    classGroups: {
      'font-size': [{ text: ['ds-xs', 'ds-sm', 'ds-base', 'ds-lg', 'ds-xl', 'ds-2xl'] }],
      rounded: [{ rounded: ['card', 'control', 'pill'] }],
      shadow: [{ shadow: ['popover', 'dialog'] }],
    },
  },
});

export function cn(...inputs: ClassValue[]): string {
  return customTwMerge(clsx(inputs));
}
