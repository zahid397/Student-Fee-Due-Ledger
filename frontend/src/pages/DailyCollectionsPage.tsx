import React, { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api, friendlyErrorMessage } from '../api/client';
import { formatBdt, formatDhakaDateTime, todayInDhaka } from '../utils/dhakaTime';

export const DailyCollectionsPage: React.FC<{ defaultBranchId: number | null }> = ({ defaultBranchId }) => {
  const [branchId, setBranchId] = useState<string>(defaultBranchId ? String(defaultBranchId) : '');
  const [date, setDate] = useState<string>(todayInDhaka());

  React.useEffect(() => {
    if (!branchId && defaultBranchId) setBranchId(String(defaultBranchId));
  }, [defaultBranchId, branchId]);

  const branchesQuery = useQuery({ queryKey: ['branches'], queryFn: api.getBranches });
  const reportQuery = useQuery({
    queryKey: ['collections', branchId, date],
    queryFn: () => api.getDailyCollections(Number(branchId), date),
    enabled: Boolean(branchId && date)
  });

  const report = reportQuery.data;

  return (
    <div className="stack">
      <h2>Daily Collection Report (Asia/Dhaka Day)</h2>

      <section className="card">
        <div className="grid-2">
          <label>
            Branch
            <select value={branchId} onChange={(e) => setBranchId(e.target.value)}>
              <option value="">Select branch</option>
              {branchesQuery.data?.map((b) => (
                <option key={b.id} value={b.id}>
                  [{b.code}] {b.name}
                </option>
              ))}
            </select>
          </label>
          <label>
            Bangladesh Date (YYYY-MM-DD)
            <input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
          </label>
        </div>
      </section>

      {reportQuery.error && <div className="alert alert-error">{friendlyErrorMessage(reportQuery.error)}</div>}
      {reportQuery.isLoading && <p>Loading daily collection report...</p>}

      {report && (
        <>
          <div className="kpi-grid">
            <div className="kpi-card">
              <span>Gross Payments ({report.paymentCount})</span>
              <strong className="text-success">{formatBdt(report.grossPaymentsTotal)}</strong>
            </div>
            <div className="kpi-card">
              <span>Reversals ({report.reversalCount})</span>
              <strong className="text-danger">-{formatBdt(report.reversalsTotal)}</strong>
            </div>
            <div className="kpi-card">
              <span>Net Collection</span>
              <strong>{formatBdt(report.netCollection)}</strong>
            </div>
          </div>

          <section className="card">
            <h3>Transactions on {report.date} — [{report.branchCode}] {report.branchName}</h3>
            {report.transactions.length === 0 ? (
              <p className="muted">No payments or reversals recorded on this date.</p>
            ) : (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Type</th>
                      <th>Receipt No</th>
                      <th>Student</th>
                      <th>Amount</th>
                      <th>Time (Asia/Dhaka)</th>
                      <th>Notes</th>
                    </tr>
                  </thead>
                  <tbody>
                    {report.transactions.map((t, idx) => (
                      <tr key={`${t.type}-${t.paymentId}-${idx}`}>
                        <td>
                          <span className={`badge ${t.type === 'PAYMENT' ? 'badge-success' : 'badge-danger'}`}>
                            {t.type}
                          </span>
                        </td>
                        <td><code>{t.receiptNumber}</code></td>
                        <td>{t.studentName}</td>
                        <td className={t.amount < 0 ? 'text-danger' : 'text-success'}>
                          <strong>{t.amount < 0 ? `-${formatBdt(Math.abs(t.amount))}` : formatBdt(t.amount)}</strong>
                        </td>
                        <td>{formatDhakaDateTime(t.occurredAt)}</td>
                        <td>{t.reason ?? '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>
        </>
      )}
    </div>
  );
};
