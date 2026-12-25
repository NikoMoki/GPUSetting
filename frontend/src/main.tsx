import React from 'react';
import ReactDOM from 'react-dom/client';
import App from './App';
import { initializeLocalSession } from './services/api';

const root = ReactDOM.createRoot(document.getElementById('root')!);

initializeLocalSession()
  .then(() => {
    root.render(
      <React.StrictMode>
        <App />
      </React.StrictMode>
    );
  })
  .catch((error: unknown) => {
    root.render(
      <main role="alert" className="m-8 rounded-lg border border-destructive p-6 text-sm">
        {error instanceof Error ? error.message : 'Local session initialization failed.'}
      </main>
    );
  });
