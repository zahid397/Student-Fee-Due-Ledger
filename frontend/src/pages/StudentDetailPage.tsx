import React, { useRef, useState } from 'react';
import { useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, friendlyErrorMessage } from '../api/client';
import {
  dhakaLocalInputToIso,
  formatBdt,
  formatDhakaDateTime,
  generateIdempotencyKey
} from '../utils/dhakaTime';

export const StudentDetailPage: React.FC<{ cashierBranchId: number | null }> = ({ cashierBranchId }) => {
  const { studentId } = useParams();
  const id = Number(studentId);
  const qc = useQueryClient();

  const [amount, setAmount] = useState('');
  const [receivedAtLocal, setReceivedAtLocal] = useState('');
  const [feedback, setFeedback] = useState<{ type: 'success' | 'error'; text: string } | null>(null);
  const [reversingId, setReversingId] = useState<number | null>(null);
  const [reverseReason, setReverseReason] = useState('');

  // Stable idempotency keys per user submission attempt (prevents duplicate financial actions on double-click/retry)
  const paymentIdemKeyRef = useRef<string>(generateIdempotencyKey());
  const reversalIdemKeyRef = useRef<string>(generateIdempotencyKey());

  const studentQuery = useQuery({
    queryKey: ['student', id],
    queryFn: () => api.getStudentDetail(id),
    enabled: !Number.isNaN(id)
  });

  const paymentMut = useMutation({
    mutationFn: (payload: { receivingBranchId: number; amount: number; receivedAt?: string; idemKey: string }) =>
      api.recordPayment(
        id,
        {
          receivingBranchId: payload.receivingBranchId,
          amount: payload.amount,
          receivedAt: payload.receivedAt
        },
        payload.idemKey
      ),
    onSuccess: (p) => {
      paymentIdemKeyRef.current = generateIdempotencyKey();
      setAmount('');
      setReceivedAtLocal('');
      qc.invalidateQueries({ queryKey: ['student', id] });
      qc.invalidateQueries({ queryKey: ['students'] });
      setFeedback({
        type: 'success',
        text: `Payment of ${formatBdt(p.amount)} recorded! Receipt No: ${p.receiptNumber}`
      });
    },
    onError: (err) => {
      // Refresh student due in case another cashier modified it concurrently
      qc.invalidateQueries({ queryKey: ['student', id] });
      paymentIdemKeyRef.current = generateIdempotencyKey();
      setFeedback({ type: 'error', text: friendlyErrorMessage(err) });
    }
  });

  const reverseMut = useMutation({
    mutationFn: ({ paymentId, reason, idemKey }: { paymentId: number; reason: string; idemKey: string }) =>
      api.reversePayment(paymentId, reason, idemKey),
    onSuccess: (p) => {
      reversalIdemKeyRef.current = generateIdempotencyKey();
      setReversingId(null);
      setReverseReason('');
      qc.invalidateQueries({ queryKey: ['student', id] });
      qc.invalidateQueries({ queryKey: ['students'] });
      setFeedback({
        type: 'success',
        text: `Payment (Receipt ${p.receiptNumber}) reversed successfully. Due balance restored.`
      });
    },
    onError: (err) => {
      reversalIdemKeyRef.current = generateIdempotencyKey();
      setFeedback({ type: 'error', text: friendlyErrorMessage(err) });
    }
  });

  if (studentQuery.isLoading) return <p>Loading student ledger...</p>;
  if (studentQuery.error) return <div className="alert alert-error">{friendlyErrorMessage(studentQuery.error)}</div>;
  const student = studentQuery.data;
  if (!student) return <div className="alert alert-error">Student not found.</div>;

  const handlePaymentSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (paymentMut.isPending) return;
    setFeedback(null);
    if (!cashierBranchId) {
      setFeedback({ type: 'error', text: 'Please select a Cashier Branch in the top dropdown first.' });
      return;
    }
    const parsedAmount = Number.parseInt(amount, 10);
    if (Number.isNaN(parsedAmount) || parsedAmount <= 0) {
      setFeedback({ type: 'error', text: 'Enter a valid positive whole Taka amount.' });
      return;
    }
    paymentMut.mutate({
      receivingBranchId: cashierBranchId,
      amount: parsedAmount,
      receivedAt: dhakaLocalInputToIso(receivedAtLocal),
      idemKey: paymentIdemKeyRef.current
    });
  };

  return (
    <div className="stack">
      <h2>
        {student.name} <span className="muted">({student.mobile})</span>
      </h2>
      <p className="muted">
        Enrollment Branch: <strong>{student.enrollmentBranchName}</strong> | Program: <strong>{student.programName}</strong>
      </p>

      {feedback && <div className={`alert alert-${feedback.type}`}>{feedback.text}</div>}

      <div className="kpi-grid">
        <div className="kpi-card">
          <span>Total Fee</span>
          <strong>{formatBdt(student.totalFee)}</strong>
        </div>
        <div className="kpi-card">
          <span>Discount ({student.discountPercent}%)</span>
          <strong>-{formatBdt(student.discountAmount)}</strong>
        </div>
        <div className="kpi-card">
          <span>Total Payable</span>
          <strong>{formatBdt(student.totalPayable)}</strong>
        </div>
        <div className="kpi-card">
          <span>Total Paid</span>
          <strong className="text-success">{formatBdt(student.totalPaid)}</strong>
        </div>
        <div className="kpi-card">
          <span>Current Due</span>
          <strong className={student.due > 0 ? 'text-danger' : 'text-success'}>{formatBdt(student.due)}</strong>
        </div>
      </div>

      <div className="grid-2">
        <section className="card">
          <h3>Enrolled Courses (Historical Fee Snapshot)</h3>
          <table className="table">
            <thead>
              <tr>
                <th>Course</th>
                <th>Fee Snapshot</th>
              </tr>
            </thead>
            <tbody>
              {student.courses.map((c) => (
                <tr key={c.courseId}>
                  <td>{c.courseName}</td>
                  <td>{formatBdt(c.feeSnapshot)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>

        <section className="card">
          <h3>Take Payment (টাকা নাও)</h3>
          <form onSubmit={handlePaymentSubmit} className="form">
            <label>
              Amount (Whole BDT) *
              <input
                type="number"
                min={1}
                step={1}
                value={amount}
                onChange={(e) => setAmount(e.target.value)}
                required
                placeholder={`Max ${student.due}`}
              />
            </label>
            <label>
              Received At (Optional — Asia/Dhaka time, leave blank for now)
              <input
                type="datetime-local"
                value={receivedAtLocal}
                onChange={(e) => setReceivedAtLocal(e.target.value)}
              />
            </label>
            <button
              className="btn btn-primary"
              type="submit"
              disabled={paymentMut.isPending || student.due === 0}
            >
              {paymentMut.isPending ? 'Processing Payment...' : 'Record Payment'}
            </button>
          </form>
        </section>
      </div>

      <section className="card">
        <h3>Payment &amp; Reversal History</h3>
        {student.payments.length === 0 ? (
          <p className="muted">No payments recorded yet.</p>
        ) : (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Receipt No</th>
                  <th>Amount</th>
                  <th>Receiving Branch</th>
                  <th>Received At (Dhaka)</th>
                  <th>Status / Reversal</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {student.payments.map((p) => (
                  <tr key={p.id} className={p.isReversed ? 'row-reversed' : ''}>
                    <td><code>{p.receiptNumber}</code></td>
                    <td><strong>{formatBdt(p.amount)}</strong></td>
                    <td>{p.receivingBranchName}</td>
                    <td>{formatDhakaDateTime(p.receivedAt)}</td>
                    <td>
                      {p.isReversed && p.reversal ? (
                        <div>
                          <span className="badge badge-danger">REVERSED</span>
                          <div className="small muted">Reason: {p.reversal.reason}</div>
                          <div className="small muted">{formatDhakaDateTime(p.reversal.reversedAt)}</div>
                        </div>
                      ) : (
                        <span className="badge badge-success">ACTIVE</span>
                      )}
                    </td>
                    <td>
                      {!p.isReversed && reversingId !== p.id && (
                        <button
                          className="btn btn-danger-outline"
                          onClick={() => {
                            setReversingId(p.id);
                            setReverseReason('');
                            reversalIdemKeyRef.current = generateIdempotencyKey();
                          }}
                        >
                          Reverse
                        </button>
                      )}
                      {reversingId === p.id && (
                        <div className="stack-sm">
                          <input
                            placeholder="Reversal reason (required)"
                            value={reverseReason}
                            onChange={(e) => setReverseReason(e.target.value)}
                          />
                          <div className="row-inline">
                            <button
                              className="btn btn-danger"
                              disabled={reverseMut.isPending || !reverseReason.trim()}
                              onClick={() =>
                                reverseMut.mutate({
                                  paymentId: p.id,
                                  reason: reverseReason.trim(),
                                  idemKey: reversalIdemKeyRef.current
                                })
                              }
                            >
                              {reverseMut.isPending ? 'Reversing...' : 'Confirm Reverse'}
                            </button>
                            <button className="btn" onClick={() => setReversingId(null)}>
                              Cancel
                            </button>
                          </div>
                        </div>
                      )}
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
