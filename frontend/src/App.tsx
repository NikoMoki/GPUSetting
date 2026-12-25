import { createBrowserRouter, RouterProvider } from 'react-router-dom';
import { Layout } from '@/components/layout/Layout';
import { GpuSettingsPage } from '@/pages/GpuSettingsPage';
import { TestingPage } from '@/pages/TestingPage';
import { AppSettingsPage } from '@/pages/AppSettingsPage';
import { ComparisonPage } from '@/pages/ComparisonPage';

const router = createBrowserRouter([
  {
    path: '/',
    element: <Layout />,
    children: [
      { index: true, element: <GpuSettingsPage /> },
      { path: 'gpu', element: <GpuSettingsPage /> },
      { path: 'testing', element: <TestingPage /> },
      { path: 'settings', element: <AppSettingsPage /> },
      { path: 'comparison', element: <ComparisonPage /> },
    ],
  },
]);

export default function App() {
  return <RouterProvider router={router} />;
}
