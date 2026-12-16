import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { MantineProvider } from '@mantine/core';
import '@mantine/core/styles.css';
import '../styles/app.css';
import { buildMantineTheme } from '../theme/themeBridge';
import { SetupApp } from './SetupApp';

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <MantineProvider theme={{ ...buildMantineTheme(null, true), primaryShade: 6 }} forceColorScheme="dark">
      <SetupApp />
    </MantineProvider>
  </StrictMode>
);
