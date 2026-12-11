import React, { useState } from 'react';
import { NavLink } from 'react-router-dom';
import {
  LayoutDashboard,
  PackageCheck,
  Boxes,
  ClipboardList,
  ThermometerSnowflake,
  ShieldCheck,
  Bot,
  LogOut,
  Activity,
  ScanBarcode,
  Truck,
  Database,
  KeyRound,
  Layers,
  Syringe
} from 'lucide-react';
import { useAuth } from '../auth/AuthContext';
import { CopilotDrawer } from './CopilotDrawer';
import { ChangePasswordModal } from './ChangePasswordModal';

export function Layout({ children }: { children: React.ReactNode }) {
  const { user, logout, hasRole } = useAuth();
  const [copilotOpen, setCopilotOpen] = useState(false);
  const [passwordModalOpen, setPasswordModalOpen] = useState(false);

  const navItems = [
    { to: '/', label: 'Dashboard', icon: LayoutDashboard, show: true },
    { to: '/live-inventory', label: 'Live Inventory', icon: Activity, show: true },
    { to: '/operations-hub', label: 'Operations Hub', icon: Layers, show: true },
    { to: '/pharma-compliance', label: 'Vaccine & Compliance', icon: Syringe, show: true },
    { to: '/receiving', label: 'Receiving (GRN)', icon: PackageCheck, show: true },
    { to: '/scanner-putaway', label: 'Scanner & Put-Away', icon: ScanBarcode, show: true },
    { to: '/batches', label: 'Batches & QA', icon: Boxes, show: true },
    { to: '/picking', label: 'FEFO Picking', icon: ClipboardList, show: true },
    { to: '/shipping-returns', label: 'Shipping & Returns', icon: Truck, show: true },
    { to: '/cold-chain', label: 'Cold Chain', icon: ThermometerSnowflake, show: true },
    { to: '/sap-erp', label: 'SAP ERP', icon: Database, show: true },
    {
      to: '/audit-logs',
      label: 'Audit Trail',
      icon: ShieldCheck,
      show: hasRole('QaOfficer', 'QcAnalyst', 'WarehouseManager', 'Admin')
    }
  ];

  return (
    <div className="min-h-screen flex bg-slate-50">
      <aside className="w-64 bg-slate-900 text-slate-100 flex flex-col">
        <div className="p-5 border-b border-slate-800">
          <div className="text-lg font-bold tracking-tight text-emerald-400">PharmaWMS</div>
          <div className="text-xs text-slate-400 mt-0.5">GxP • 21 CFR Part 11 • AI</div>
        </div>

        <nav className="flex-1 p-3 space-y-1">
          {navItems
            .filter((n) => n.show)
            .map((item) => {
              const Icon = item.icon;
              return (
                <NavLink
                  key={item.to}
                  to={item.to}
                  end={item.to === '/'}
                  className={({ isActive }) =>
                    `flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm font-medium transition ${
                      isActive
                        ? 'bg-emerald-600 text-white'
                        : 'text-slate-300 hover:bg-slate-800 hover:text-white'
                    }`
                  }
                >
                  <Icon className="w-4 h-4" />
                  {item.label}
                </NavLink>
              );
            })}
        </nav>

        <div className="p-4 border-t border-slate-800 space-y-3">
          <button
            onClick={() => setCopilotOpen(true)}
            className="w-full flex items-center justify-center gap-2 px-3 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-500 text-white text-sm font-medium transition"
          >
            <Bot className="w-4 h-4" />
            AI Copilot (MAF)
          </button>

          <div className="text-xs text-slate-400">
            <div className="font-semibold text-slate-200 truncate">{user?.fullName}</div>
            <div className="text-emerald-400">{user?.role}</div>
          </div>

          <button
            onClick={() => setPasswordModalOpen(true)}
            className="w-full flex items-center gap-2 px-3 py-1.5 rounded text-xs text-slate-300 hover:bg-slate-800"
          >
            <KeyRound className="w-3.5 h-3.5" />
            Update Password
          </button>

          <button
            onClick={() => { void logout(); }}
            className="w-full flex items-center gap-2 px-3 py-1.5 rounded text-xs text-slate-300 hover:bg-slate-800"
          >
            <LogOut className="w-3.5 h-3.5" />
            Sign Out
          </button>
        </div>
      </aside>

      <main className="flex-1 p-6 overflow-auto">{children}</main>

      <CopilotDrawer open={copilotOpen} onClose={() => setCopilotOpen(false)} />
      <ChangePasswordModal open={passwordModalOpen} onClose={() => setPasswordModalOpen(false)} />
    </div>
  );
}
