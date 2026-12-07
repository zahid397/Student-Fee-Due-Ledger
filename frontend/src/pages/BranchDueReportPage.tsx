import React, { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api, friendlyErrorMessage } from '../api/client';
import { formatBdt } from '../utils/dhakaTime';

export const BranchDueReportPage: React.FC<{ defaultBranchId: number | null }> = ({ defaultBranchId }) => {
  const [branchId, setBranchId] = useState<string>(defaultBranchId ? String(defaultBranchId) : '');

  React.useEffect(() => {
    if (!branchId && defaultBranchId) setBranchId(String(defaultBranchId));
  }, [defaultBranchId, branchId]);

  const branchesQuery = useQuery({ queryKey: ['branches'], queryFn: api.getBranches });
  const dueQuery = useQuery({
    queryKey: ['branch-dues', branchId],
    queryFn: () => api.getBranchDues(Number(branchId)),
    enabled: Boolean(branchId)
  });

  const report = dueQuery.data;

  return (
    <div className="stack">
      <h2>Branch Due Report (By Enrollment Branch &amp; Program)</h2>
      <section className="card">
        <label>
          Enrollment Branch
          <select value={branchId} onChange={(e) => setBranchId(e.target.value)}>
            <option value="">Select branch</option>
            {branchesQuery.data?.map((b) => (
              <option key={b.id} value={b.id}>
                [{b.code}] {b.name}
              </option>
            ))}
          </select>
        </label>
      </section>

      {dueQuery.error && <div className="alert alert-error">{friendlyErrorMessage(dueQuery.error)}</div>}
      {dueQuery.isLoading && <p>Loading branch due report...</p>}

      {report && (
        <>
          <div className="kpi-grid">
            <div className="kpi-card">
              <span>Enrolled Students</span>
              <strong>{report.totalStudents}</strong>
            </div>
            <div className="kpi-card">
              <span>Total Outstanding Due</span>
              <strong className="text-danger">{formatBdt(report.totalDue)}</strong>
            </div>
          </div>

          <section className="card">
            <h3>Program-wise Breakdown — [{report.branchCode}] {report.branchName}</h3>
            {report.programs.length === 0 ? (
              <p className="muted">No students enrolled at this branch yet.</p>
            ) : (
              <table className="table">
                <thead>
                  <tr>
                    <th>Program</th>
                    <th>Students</th>
                    <th>Total Payable</th>
                    <th>Total Paid</th>
                    <th>Total Due</th>
                  </tr>
                </thead>
                <tbody>
                  {report.programs.map((p) => (
                    <tr key={p.programId}>
                      <td><strong>{p.programName}</strong></td>
                      <td>{p.studentCount}</td>
                      <td>{formatBdt(p.totalPayable)}</td>
                      <td>{formatBdt(p.totalPaid)}</td>
                      <td className={p.totalDue > 0 ? 'text-danger' : 'text-success'}>
                        <strong>{formatBdt(p.totalDue)}</strong>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>
        </>
      )}
    </div>
  );
};
