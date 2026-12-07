export interface BranchDto {
  id: number;
  code: string;
  name: string;
  createdAt: string;
}

export interface CourseDto {
  id: number;
  programId: number;
  name: string;
  currentFee: number;
  updatedAt: string;
}

export interface ProgramDto {
  id: number;
  name: string;
  courses: CourseDto[];
  createdAt: string;
}

export interface EnrollmentCourseSnapshotDto {
  courseId: number;
  courseName: string;
  feeSnapshot: number;
}

export interface ReversalDto {
  id: number;
  paymentId: number;
  reason: string;
  reversedAt: string;
  reversedAtDhaka: string;
}

export interface PaymentDto {
  id: number;
  studentId: number;
  receivingBranchId: number;
  receivingBranchName: string;
  receiptNumber: string;
  amount: number;
  receivedAt: string;
  receivedAtDhaka: string;
  isReversed: boolean;
  reversal: ReversalDto | null;
}

export interface StudentSummaryDto {
  id: number;
  name: string;
  mobile: string;
  enrollmentBranchId: number;
  enrollmentBranchName: string;
  programId: number;
  programName: string;
  totalFee: number;
  discountPercent: number;
  discountAmount: number;
  totalPayable: number;
  totalPaid: number;
  due: number;
  createdAt: string;
}

export interface StudentDetailDto extends StudentSummaryDto {
  courses: EnrollmentCourseSnapshotDto[];
  payments: PaymentDto[];
}

export interface CollectionTransactionDto {
  type: 'PAYMENT' | 'REVERSAL';
  paymentId: number;
  receiptNumber: string;
  studentId: number;
  studentName: string;
  amount: number;
  occurredAt: string;
  occurredAtDhaka: string;
  reason: string | null;
}

export interface DailyCollectionReportDto {
  branchId: number;
  branchCode: string;
  branchName: string;
  date: string;
  grossPaymentsTotal: number;
  paymentCount: number;
  reversalsTotal: number;
  reversalCount: number;
  netCollection: number;
  transactions: CollectionTransactionDto[];
}

export interface ProgramDueBreakdownDto {
  programId: number;
  programName: string;
  studentCount: number;
  totalPayable: number;
  totalPaid: number;
  totalDue: number;
}

export interface BranchDueReportDto {
  branchId: number;
  branchCode: string;
  branchName: string;
  totalStudents: number;
  totalDue: number;
  programs: ProgramDueBreakdownDto[];
}
