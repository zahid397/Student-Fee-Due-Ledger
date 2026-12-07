import React, { useState } from 'react';
import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { api, friendlyErrorMessage } from '../api/client';
import { formatBdt } from '../utils/dhakaTime';

export const StudentListPage: React.FC = () => {
  const [search, setSearch] = useState('');
  const { data: students, isLoading, error } = useQuery({
    queryKey: ['students', search],
    queryFn: () => api.getStudents(search)
  });

  return (
    <div className="stack">
      <div className="row-between">
        <h2>Students &amp; Due Ledger</h2>
        <input
          className="search-input"
          placeholder="Search by name or mobile..."
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
      </div>

      {error && <div className="alert alert-error">{friendlyErrorMessage(error)}</div>}

      <section className="card">
        {isLoading ? (
          <p>Loading students...</p>
        ) : !students || students.length === 0 ? (
          <p className="muted">No students found.</p>
        ) : (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Student</th>
                  <th>Mobile</th>
                  <th>Branch</th>
                  <th>Program</th>
                  <th>Total Payable</th>
                  <th>Total Paid</th>
                  <th>Current Due</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {students.map((s) => (
                  <tr key={s.id}>
                    <td><strong>{s.name}</strong></td>
                    <td>{s.mobile}</td>
                    <td>{s.enrollmentBranchName}</td>
                    <td>{s.programName}</td>
                    <td>{formatBdt(s.totalPayable)}</td>
                    <td>{formatBdt(s.totalPaid)}</td>
                    <td className={s.due > 0 ? 'text-danger' : 'text-success'}>
                      <strong>{formatBdt(s.due)}</strong>
                    </td>
                    <td>
                      <Link className="btn" to={`/students/${s.id}`}>
                        View Details
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  );
};
