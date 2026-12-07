import React from 'react';
import { NavLink } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { api, friendlyErrorMessage } from '../api/client';

interface LayoutProps {
  selectedBranchId: number | null;
  onSelectBranch: (id: number) => void;
  children: React.ReactNode;
}

export const Layout: React.FC<LayoutProps> = ({ selectedBranchId, onSelectBranch, children }) => {
  const { data: branches, isLoading, error } = useQuery({
    queryKey: ['branches'],
    queryFn: api.getBranches
  });

  React.useEffect(() => {
    if (branches && branches.length > 0 && selectedBranchId === null) {
      onSelectBranch(branches[0].id);
    }
  }, [branches, selectedBranchId, onSelectBranch]);

  return (
    <div className="app-shell">
      <header className="topbar">
        <div className="topbar-inner">
          <div>
            <h1 className="brand-title">Student Fee &amp; Due Ledger</h1>
            <span className="brand-subtitle">All dates shown in Bangladesh Time (Asia/Dhaka, UTC+6)</span>
          </div>
          <div className="branch-picker">
            <label htmlFor="cashier-branch-select">Cashier Branch:</label>
            <select
              id="cashier-branch-select"
              value={selectedBranchId ?? ''}
              onChange={(e) => onSelectBranch(Number(e.target.value))}
              disabled={isLoading || !branches || branches.length === 0}
            >
              {!branches || branches.length === 0 ? (
                <option value="">No branches yet — create in Admin Setup</option>
              ) : (
                branches.map((b) => (
                  <option key={b.id} value={b.id}>
                    [{b.code}] {b.name}
                  </option>
                ))
              )}
            </select>
          </div>
        </div>
        <nav className="navbar">
          <NavLink to="/admin">Admin Setup</NavLink>
          <NavLink to="/enroll">Enroll Student</NavLink>
          <NavLink to="/students">Student List</NavLink>
          <NavLink to="/collections">Daily Collections</NavLink>
          <NavLink to="/dues">Branch Due Report</NavLink>
        </nav>
      </header>

      <main className="container">
        {error && <div className="alert alert-error">{friendlyErrorMessage(error)}</div>}
        {children}
      </main>
    </div>
  );
};
