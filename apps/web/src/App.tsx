import React from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AuthProvider, useAuth } from './auth/AuthContext';
import { Layout } from './components/Layout';
import type { UserProfile } from './types/wms';
import { LoginPage } from './pages/LoginPage';
import { DashboardPage } from './pages/DashboardPage';
import { ReceivingPage } from './pages/ReceivingPage';
import { BatchesPage } from './pages/BatchesPage';
import { PickingPage } from './pages/PickingPage';
import { ColdChainPage } from './pages/ColdChainPage';
import { AuditLogsPage } from './pages/AuditLogsPage';
import { LiveInventoryPage } from './pages/LiveInventoryPage';
import { ScannerPutawayPage } from './pages/ScannerPutawayPage';
import { ShippingReturnsPage } from './pages/ShippingReturnsPage';
import { SapIntegrationPage } from './pages/SapIntegrationPage';
import { OperationsHubPage } from './pages/OperationsHubPage';
import { PharmaCompliancePage } from './pages/PharmaCompliancePage';

const queryClient = new QueryClient();

function ProtectedRoute({ children, roles }: { children: React.ReactNode; roles?: UserProfile['role'][] }) {
  const { user, hasRole } = useAuth();
  if (!user) return <Navigate to="/login" replace />;
  if (roles && !hasRole(...roles)) return <Navigate to="/" replace />;
  return <Layout>{children}</Layout>;
}

export default function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <BrowserRouter>
          <Routes>
            <Route path="/login" element={<LoginPage />} />
            <Route path="/" element={<ProtectedRoute><DashboardPage /></ProtectedRoute>} />
            <Route path="/live-inventory" element={<ProtectedRoute><LiveInventoryPage /></ProtectedRoute>} />
            <Route path="/operations-hub" element={<ProtectedRoute><OperationsHubPage /></ProtectedRoute>} />
            <Route path="/pharma-compliance" element={<ProtectedRoute><PharmaCompliancePage /></ProtectedRoute>} />
            <Route path="/receiving" element={<ProtectedRoute><ReceivingPage /></ProtectedRoute>} />
            <Route path="/scanner-putaway" element={<ProtectedRoute><ScannerPutawayPage /></ProtectedRoute>} />
            <Route path="/batches" element={<ProtectedRoute><BatchesPage /></ProtectedRoute>} />
            <Route path="/picking" element={<ProtectedRoute><PickingPage /></ProtectedRoute>} />
            <Route path="/shipping-returns" element={<ProtectedRoute><ShippingReturnsPage /></ProtectedRoute>} />
            <Route path="/cold-chain" element={<ProtectedRoute><ColdChainPage /></ProtectedRoute>} />
            <Route path="/sap-erp" element={<ProtectedRoute><SapIntegrationPage /></ProtectedRoute>} />
            <Route
              path="/audit-logs"
              element={
                <ProtectedRoute roles={['QaOfficer', 'QcAnalyst', 'WarehouseManager', 'Admin']}>
                  <AuditLogsPage />
                </ProtectedRoute>
              }
            />
          </Routes>
        </BrowserRouter>
      </AuthProvider>
    </QueryClientProvider>
  );
}
