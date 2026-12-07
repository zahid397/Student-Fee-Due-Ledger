import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, friendlyErrorMessage } from '../api/client';
import { formatBdt } from '../utils/dhakaTime';

export const AdminSetupPage: React.FC = () => {
  const qc = useQueryClient();
  const [branchName, setBranchName] = useState('');
  const [branchCode, setBranchCode] = useState('');
  const [programName, setProgramName] = useState('');
  const [courses, setCourses] = useState([{ name: '', currentFee: '' }]);
  const [editingFees, setEditingFees] = useState<Record<number, string>>({});
  const [feedback, setFeedback] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  const branchesQuery = useQuery({ queryKey: ['branches'], queryFn: api.getBranches });
  const programsQuery = useQuery({ queryKey: ['programs'], queryFn: api.getPrograms });

  const createBranchMut = useMutation({
    mutationFn: api.createBranch,
    onSuccess: (b) => {
      qc.invalidateQueries({ queryKey: ['branches'] });
      setBranchName('');
      setBranchCode('');
      setFeedback({ type: 'success', text: `Branch "[${b.code}] ${b.name}" created.` });
    },
    onError: (err) => setFeedback({ type: 'error', text: friendlyErrorMessage(err) })
  });

  const createProgramMut = useMutation({
    mutationFn: api.createProgram,
    onSuccess: (p) => {
      qc.invalidateQueries({ queryKey: ['programs'] });
      setProgramName('');
      setCourses([{ name: '', currentFee: '' }]);
      setFeedback({ type: 'success', text: `Program "${p.name}" created with ${p.courses.length} course(s).` });
    },
    onError: (err) => setFeedback({ type: 'error', text: friendlyErrorMessage(err) })
  });

  const updateFeeMut = useMutation({
    mutationFn: ({ courseId, fee }: { courseId: number; fee: number }) => api.updateCourseFee(courseId, fee),
    onSuccess: (c) => {
      qc.invalidateQueries({ queryKey: ['programs'] });
      setFeedback({
        type: 'success',
        text: `Updated "${c.name}" fee to ${formatBdt(c.currentFee)}. Existing student fee snapshots remain unchanged.`
      });
    },
    onError: (err) => setFeedback({ type: 'error', text: friendlyErrorMessage(err) })
  });

  const handleBranchSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    setFeedback(null);
    createBranchMut.mutate({ name: branchName.trim(), code: branchCode.trim() || undefined });
  };

  const handleProgramSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    setFeedback(null);
    const parsedCourses = courses.map((c) => ({
      name: c.name.trim(),
      currentFee: Number.parseInt(c.currentFee, 10)
    }));
    if (parsedCourses.some((c) => !c.name || Number.isNaN(c.currentFee) || c.currentFee < 0)) {
      setFeedback({ type: 'error', text: 'Every course requires a name and a non-negative whole Taka fee.' });
      return;
    }
    createProgramMut.mutate({ name: programName.trim(), courses: parsedCourses });
  };

  return (
    <div className="stack">
      <h2>Admin Setup — Branches, Programs &amp; Courses</h2>
      {feedback && <div className={`alert alert-${feedback.type}`}>{feedback.text}</div>}

      <div className="grid-2">
        <section className="card">
          <h3>Create Branch</h3>
          <form onSubmit={handleBranchSubmit} className="form">
            <label>
              Branch Name *
              <input value={branchName} onChange={(e) => setBranchName(e.target.value)} required placeholder="e.g. Dhaka - Dhanmondi" />
            </label>
            <label>
              3-Digit Code (optional, auto-assigned if blank)
              <input value={branchCode} onChange={(e) => setBranchCode(e.target.value)} maxLength={3} placeholder="e.g. 001" />
            </label>
            <button className="btn btn-primary" type="submit" disabled={createBranchMut.isPending}>
              {createBranchMut.isPending ? 'Creating...' : 'Create Branch'}
            </button>
          </form>

          <h4>Existing Branches</h4>
          {branchesQuery.isLoading ? (
            <p>Loading branches...</p>
          ) : (
            <ul className="simple-list">
              {branchesQuery.data?.map((b) => (
                <li key={b.id}>
                  <strong>[{b.code}]</strong> {b.name}
                </li>
              ))}
              {branchesQuery.data?.length === 0 && <li className="muted">No branches created yet.</li>}
            </ul>
          )}
        </section>

        <section className="card">
          <h3>Create Program with Courses</h3>
          <form onSubmit={handleProgramSubmit} className="form">
            <label>
              Program Name *
              <input value={programName} onChange={(e) => setProgramName(e.target.value)} required placeholder="e.g. Web Development - Spring 2027" />
            </label>

            <div className="stack-sm">
              <strong>Courses (Whole BDT)</strong>
              {courses.map((c, idx) => (
                <div key={idx} className="row-inline">
                  <input
                    placeholder="Course name"
                    value={c.name}
                    onChange={(e) => {
                      const next = [...courses];
                      next[idx].name = e.target.value;
                      setCourses(next);
                    }}
                    required
                  />
                  <input
                    type="number"
                    min={0}
                    step={1}
                    placeholder="Fee (BDT)"
                    value={c.currentFee}
                    onChange={(e) => {
                      const next = [...courses];
                      next[idx].currentFee = e.target.value;
                      setCourses(next);
                    }}
                    required
                  />
                  {courses.length > 1 && (
                    <button
                      type="button"
                      className="btn btn-danger-outline"
                      onClick={() => setCourses(courses.filter((_, i) => i !== idx))}
                    >
                      Remove
                    </button>
                  )}
                </div>
              ))}
              <button
                type="button"
                className="btn"
                onClick={() => setCourses([...courses, { name: '', currentFee: '' }])}
              >
                + Add Another Course
              </button>
            </div>

            <button className="btn btn-primary" type="submit" disabled={createProgramMut.isPending}>
              {createProgramMut.isPending ? 'Saving...' : 'Create Program'}
            </button>
          </form>
        </section>
      </div>

      <section className="card">
        <h3>Programs &amp; Current Course Fees</h3>
        {programsQuery.isLoading && <p>Loading programs...</p>}
        {programsQuery.data?.length === 0 && <p className="muted">No programs yet.</p>}
        {programsQuery.data?.map((p) => (
          <div key={p.id} className="program-block">
            <h4>{p.name}</h4>
            <table className="table">
              <thead>
                <tr>
                  <th>Course</th>
                  <th>Current Fee</th>
                  <th>Update Fee (BDT)</th>
                </tr>
              </thead>
              <tbody>
                {p.courses.map((c) => (
                  <tr key={c.id}>
                    <td>{c.name}</td>
                    <td>{formatBdt(c.currentFee)}</td>
                    <td>
                      <div className="row-inline">
                        <input
                          type="number"
                          min={0}
                          step={1}
                          placeholder={String(c.currentFee)}
                          value={editingFees[c.id] ?? ''}
                          onChange={(e) => setEditingFees({ ...editingFees, [c.id]: e.target.value })}
                        />
                        <button
                          className="btn"
                          disabled={updateFeeMut.isPending}
                          onClick={() => {
                            const val = Number.parseInt(editingFees[c.id] ?? '', 10);
                            if (Number.isNaN(val) || val < 0) {
                              setFeedback({ type: 'error', text: 'Enter a valid non-negative integer fee.' });
                              return;
                            }
                            updateFeeMut.mutate({ courseId: c.id, fee: val });
                          }}
                        >
                          Update Fee
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ))}
      </section>
    </div>
  );
};
