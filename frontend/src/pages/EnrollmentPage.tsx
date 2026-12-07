import React, { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, friendlyErrorMessage } from '../api/client';
import type { StudentDetailDto } from '../types/api';
import { formatBdt } from '../utils/dhakaTime';

export const EnrollmentPage: React.FC<{ defaultBranchId: number | null }> = ({ defaultBranchId }) => {
  const qc = useQueryClient();
  const [name, setName] = useState('');
  const [mobile, setMobile] = useState('');
  const [branchId, setBranchId] = useState<string>(defaultBranchId ? String(defaultBranchId) : '');
  const [programId, setProgramId] = useState<string>('');
  const [selectedCourseIds, setSelectedCourseIds] = useState<number[]>([]);
  const [discountPercent, setDiscountPercent] = useState('0');
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [enrolled, setEnrolled] = useState<StudentDetailDto | null>(null);

  const branchesQuery = useQuery({ queryKey: ['branches'], queryFn: api.getBranches });
  const programsQuery = useQuery({ queryKey: ['programs'], queryFn: api.getPrograms });

  React.useEffect(() => {
    if (!branchId && defaultBranchId) setBranchId(String(defaultBranchId));
  }, [defaultBranchId, branchId]);

  const selectedProgram = useMemo(
    () => programsQuery.data?.find((p) => p.id === Number(programId)),
    [programsQuery.data, programId]
  );

  const enrollMut = useMutation({
    mutationFn: api.enrollStudent,
    onSuccess: (student) => {
      qc.invalidateQueries({ queryKey: ['students'] });
      setEnrolled(student);
      setErrorMsg(null);
      setName('');
      setMobile('');
      setSelectedCourseIds([]);
      setDiscountPercent('0');
    },
    onError: (err) => setErrorMsg(friendlyErrorMessage(err))
  });

  const toggleCourse = (id: number) => {
    setSelectedCourseIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  };

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    setErrorMsg(null);
    const disc = Number(discountPercent);
    if (Number.isNaN(disc) || disc < 0 || disc > 100) {
      setErrorMsg('Discount percent must be between 0 and 100.');
      return;
    }
    if (selectedCourseIds.length === 0) {
      setErrorMsg('Select at least one course.');
      return;
    }
    enrollMut.mutate({
      name: name.trim(),
      mobile: mobile.trim(),
      enrollmentBranchId: Number(branchId),
      programId: Number(programId),
      courseIds: selectedCourseIds,
      discountPercent: disc
    });
  };

  return (
    <div className="stack">
      <h2>Student Enrollment</h2>
      {errorMsg && <div className="alert alert-error">{errorMsg}</div>}

      <section className="card">
        <form onSubmit={handleSubmit} className="form">
          <div className="grid-2">
            <label>
              Student Name *
              <input value={name} onChange={(e) => setName(e.target.value)} required placeholder="Full name" />
            </label>
            <label>
              Mobile Number *
              <input value={mobile} onChange={(e) => setMobile(e.target.value)} required placeholder="017XXXXXXXX" />
            </label>
            <label>
              Enrollment Branch *
              <select value={branchId} onChange={(e) => setBranchId(e.target.value)} required>
                <option value="">Select branch</option>
                {branchesQuery.data?.map((b) => (
                  <option key={b.id} value={b.id}>
                    [{b.code}] {b.name}
                  </option>
                ))}
              </select>
            </label>
            <label>
              Program *
              <select
                value={programId}
                onChange={(e) => {
                  setProgramId(e.target.value);
                  setSelectedCourseIds([]);
                }}
                required
              >
                <option value="">Select program</option>
                {programsQuery.data?.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.name}
                  </option>
                ))}
              </select>
            </label>
          </div>

          {selectedProgram && (
            <div className="stack-sm">
              <strong>Select Courses *</strong>
              <div className="checkbox-grid">
                {selectedProgram.courses.map((c) => (
                  <label key={c.id} className="checkbox-item">
                    <input
                      type="checkbox"
                      checked={selectedCourseIds.includes(c.id)}
                      onChange={() => toggleCourse(c.id)}
                    />
                    <span>
                      {c.name} — <strong>{formatBdt(c.currentFee)}</strong>
                    </span>
                  </label>
                ))}
              </div>
            </div>
          )}

          <label>
            Discount Percentage (0–100, max 2 decimals)
            <input
              type="number"
              min={0}
              max={100}
              step="0.01"
              value={discountPercent}
              onChange={(e) => setDiscountPercent(e.target.value)}
            />
          </label>

          <button className="btn btn-primary" type="submit" disabled={enrollMut.isPending}>
            {enrollMut.isPending ? 'Enrolling...' : 'Enroll Student'}
          </button>
        </form>
      </section>

      {enrolled && (
        <section className="card alert-success">
          <h3>Enrollment Confirmed — {enrolled.name}</h3>
          <p>
            Branch: <strong>{enrolled.enrollmentBranchName}</strong> | Program: <strong>{enrolled.programName}</strong>
          </p>
          <table className="table">
            <thead>
              <tr>
                <th>Course</th>
                <th>Original Fee Snapshot</th>
              </tr>
            </thead>
            <tbody>
              {enrolled.courses.map((c) => (
                <tr key={c.courseId}>
                  <td>{c.courseName}</td>
                  <td>{formatBdt(c.feeSnapshot)}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <div className="summary-row">
            <span>Total Fee: <strong>{formatBdt(enrolled.totalFee)}</strong></span>
            <span>Discount ({enrolled.discountPercent}%): <strong>-{formatBdt(enrolled.discountAmount)}</strong></span>
            <span>Final Payable: <strong>{formatBdt(enrolled.totalPayable)}</strong></span>
          </div>
          <Link className="btn btn-primary" to={`/students/${enrolled.id}`}>
            Open Student Ledger &amp; Take Payment →
          </Link>
        </section>
      )}
    </div>
  );
};
