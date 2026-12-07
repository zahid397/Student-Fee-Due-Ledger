import React, { useState } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ErrorBoundary } from './components/ErrorBoundary';
import { Layout } from './components/Layout';
import { AdminSetupPage } from './pages/AdminSetupPage';
import { EnrollmentPage } from './pages/EnrollmentPage';
import { StudentListPage } from './pages/StudentListPage';
import { StudentDetailPage } from './pages/StudentDetailPage';
import { DailyCollectionsPage } from './pages/DailyCollectionsPage';
import { BranchDueReportPage } from './pages/BranchDueReportPage';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: { retry: 1, refetchOnWindowFocus: false }
  }
});

export const App: React.FC = () => {
  const [selectedBranchId, setSelectedBranchId] = useState<number | null>(() => {
    const saved = localStorage.getItem('cashierBranchId');
    return saved ? Number(saved) : null;
  });

  const handleSelectBranch = (id: number) => {
    setSelectedBranchId(id);
    localStorage.setItem('cashierBranchId', String(id));
  };

  return (
    <ErrorBoundary>
      <QueryClientProvider client={queryClient}>
        <BrowserRouter>
          <Layout selectedBranchId={selectedBranchId} onSelectBranch={handleSelectBranch}>
            <Routes>
              <Route path="/" element={<Navigate to="/students" replace />} />
              <Route path="/admin" element={<AdminSetupPage />} />
              <Route path="/enroll" element={<EnrollmentPage defaultBranchId={selectedBranchId} />} />
              <Route path="/students" element={<StudentListPage />} />
              <Route path="/students/:studentId" element={<StudentDetailPage cashierBranchId={selectedBranchId} />} />
              <Route path="/collections" element={<DailyCollectionsPage defaultBranchId={selectedBranchId} />} />
              <Route path="/dues" element={<BranchDueReportPage defaultBranchId={selectedBranchId} />} />
              <Route path="*" element={<Navigate to="/students" replace />} />
            </Routes>
          </Layout>
        </BrowserRouter>
      </QueryClientProvider>
    </ErrorBoundary>
  );
};
