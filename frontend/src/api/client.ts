import type {
  BranchDto,
  BranchDueReportDto,
  CourseDto,
  DailyCollectionReportDto,
  PaymentDto,
  ProgramDto,
  StudentDetailDto,
  StudentSummaryDto
} from '../types/api';

const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:8080').replace(/\/$/, '');

export class ApiError extends Error {
  status: number;
  code: string;

  constructor(status: number, code: string, message: string) {
    super(message);
    this.status = status;
    this.code = code;
  }
}

export function friendlyErrorMessage(err: unknown): string {
  if (err instanceof ApiError) {
    return err.message;
  }
  if (err instanceof TypeError && err.message.toLowerCase().includes('fetch')) {
    return 'Cannot connect to backend server. Please verify the API is running at ' + API_BASE_URL;
  }
  if (err instanceof Error) {
    return err.message;
  }
  return 'An unexpected error occurred. Please try again.';
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`${API_BASE_URL}${path}`, {
      ...options,
      headers: {
        'Content-Type': 'application/json',
        ...(options.headers || {})
      }
    });
  } catch {
    throw new ApiError(
      0,
      'NETWORK_ERROR',
      `Server unavailable at ${API_BASE_URL}. Please check if the backend service is running.`
    );
  }

  const text = await response.text();
  let parsed: Record<string, unknown> | null = null;
  if (text) {
    try {
      parsed = JSON.parse(text);
    } catch {
      parsed = null;
    }
  }

  if (!response.ok) {
    const message =
      (parsed?.message as string) ||
      (parsed?.title as string) ||
      `Request failed with status ${response.status}.`;
    const code = (parsed?.error as string) || `HTTP_${response.status}`;
    throw new ApiError(response.status, code, message);
  }

  return (parsed as T) ?? ({} as T);
}

export const api = {
  getBranches: () => request<BranchDto[]>('/branches'),
  createBranch: (body: { name: string; code?: string }) =>
    request<BranchDto>('/branches', { method: 'POST', body: JSON.stringify(body) }),

  getPrograms: () => request<ProgramDto[]>('/programs'),
  createProgram: (body: { name: string; courses: { name: string; currentFee: number }[] }) =>
    request<ProgramDto>('/programs', { method: 'POST', body: JSON.stringify(body) }),
  updateCourseFee: (courseId: number, currentFee: number) =>
    request<CourseDto>(`/courses/${courseId}`, { method: 'PATCH', body: JSON.stringify({ currentFee }) }),

  getStudents: (search?: string) => {
    const qs = search?.trim() ? `?search=${encodeURIComponent(search.trim())}` : '';
    return request<StudentSummaryDto[]>(`/students${qs}`);
  },
  getStudentDetail: (studentId: number) => request<StudentDetailDto>(`/students/${studentId}`),
  enrollStudent: (body: {
    name: string;
    mobile: string;
    enrollmentBranchId: number;
    programId: number;
    courseIds: number[];
    discountPercent: number;
  }) => request<StudentDetailDto>('/students', { method: 'POST', body: JSON.stringify(body) }),

  recordPayment: (
    studentId: number,
    body: { receivingBranchId: number; amount: number; receivedAt?: string },
    idempotencyKey: string
  ) =>
    request<PaymentDto>(`/students/${studentId}/payments`, {
      method: 'POST',
      headers: { 'Idempotency-Key': idempotencyKey },
      body: JSON.stringify(body)
    }),

  reversePayment: (paymentId: number, reason: string, idempotencyKey: string) =>
    request<PaymentDto>(`/payments/${paymentId}/reversal`, {
      method: 'POST',
      headers: { 'Idempotency-Key': idempotencyKey },
      body: JSON.stringify({ reason })
    }),

  getDailyCollections: (branchId: number, date: string) =>
    request<DailyCollectionReportDto>(`/branches/${branchId}/collections?date=${encodeURIComponent(date)}`),

  getBranchDues: (branchId: number) =>
    request<BranchDueReportDto>(`/branches/${branchId}/dues`)
};
