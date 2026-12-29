import { iwsdkDev } from '@iwsdk/vite-plugin-dev';
import { defineConfig } from 'vite';

export default defineConfig(({ mode }) => {
  const native = mode === 'metavr' || mode === 'native-dev';
  const quest = mode === 'quest' || mode === 'native-dev';
  return {
    base: './',
    plugins: [
      ...(native
        ? [
            {
              name: 'turbo-native-entry',
              transformIndexHtml: {
                order: 'pre' as const,
                handler: () =>
                  '<!doctype html><html lang="en"><head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>TurboVerse VR</title></head><body><div id="viewport"></div><script type="module" src="/src/native/main.ts"></script></body></html>',
              },
            },
          ]
        : []),
      ...(quest ? [iwsdkDev()] : []),
    ],
    build: {
      sourcemap: !native,
      assetsInlineLimit: 0,
    },
    server: {
      host: quest ? '0.0.0.0' : '127.0.0.1',
      port: quest ? 5180 : 5173,
      strictPort: true,
    },
    preview: {
      host: '127.0.0.1',
      port: 4173,
      strictPort: true,
    },
  };
});
