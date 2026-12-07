namespace StudentFeeLedger.Api.Domain;

/// <summary>
/// Pure financial arithmetic rules for whole Bangladeshi Taka (BDT).
/// Strictly avoids binary floating-point math.
/// </summary>
public static class FinancialCalculator
{
    public const long MaxReceiptSequencePerBranch = 9_999_999L;

    public static void ValidateDiscountPercent(decimal discountPercent)
    {
        if (discountPercent < 0m || discountPercent > 100m)
        {
            throw new DomainValidationException("Discount percent must be between 0 and 100 inclusive.");
        }

        // Enforce maximum 2 decimal places
        if (decimal.Round(discountPercent, 2) != discountPercent)
        {
            throw new DomainValidationException("Discount percent can have at most 2 decimal places.");
        }
    }

    /// <summary>
    /// Total Discount = ROUND_HALF_UP(Total Fee * Discount Percent / 100).
    /// Exactly .5 rounds upward (e.g. 87.5 -> 88).
    /// </summary>
    public static (long TotalFee, long DiscountAmount, long TotalPayable) CalculateEnrollmentTotals(
        IEnumerable<long> courseFees,
        decimal discountPercent)
    {
        ValidateDiscountPercent(discountPercent);

        long totalFee = 0;
        foreach (var fee in courseFees)
        {
            if (fee < 0)
            {
                throw new DomainValidationException("Course fee cannot be negative.");
            }
            totalFee = checked(totalFee + fee);
        }

        decimal rawDiscount = (totalFee * discountPercent) / 100m;
        long discountAmount = (long)Math.Round(rawDiscount, 0, MidpointRounding.AwayFromZero);
        long totalPayable = checked(totalFee - discountAmount);

        return (totalFee, discountAmount, totalPayable);
    }

    public static long CalculateDue(long totalPayable, long totalNonReversedPayments)
    {
        return checked(totalPayable - totalNonReversedPayments);
    }

    /// <summary>
    /// Formats a 10-digit receipt number: 3-digit branch code + 7-digit zero-padded sequence.
    /// Example: branchCode="001", sequence=1 -> "0010000001".
    /// </summary>
    public static string FormatReceiptNumber(string branchCode, long sequenceNumber)
    {
        if (string.IsNullOrWhiteSpace(branchCode) || branchCode.Length != 3 || !branchCode.All(char.IsDigit))
        {
            throw new DomainValidationException("Branch code must be exactly 3 digits.");
        }

        if (sequenceNumber < 1 || sequenceNumber > MaxReceiptSequencePerBranch)
        {
            throw new DomainConflictException(
                $"Receipt counter capacity exceeded for branch {branchCode} (max {MaxReceiptSequencePerBranch}).");
        }

        return $"{branchCode}{sequenceNumber:D7}";
    }
}
