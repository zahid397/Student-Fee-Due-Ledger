using StudentFeeLedger.Api.Domain;
using Xunit;

namespace StudentFeeLedger.Tests;

public sealed class FinancialCalculatorTests
{
    [Fact]
    public void CalculateEnrollmentTotals_HalfUpRounding_87Point5Becomes88()
    {
        // 1750 * 5% = 87.5 -> must round UP to 88
        var (totalFee, discountAmount, totalPayable) =
            FinancialCalculator.CalculateEnrollmentTotals(new long[] { 1000, 750 }, 5m);

        Assert.Equal(1750, totalFee);
        Assert.Equal(88, discountAmount);
        Assert.Equal(1662, totalPayable);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(100.01)]
    [InlineData(12.345)]
    public void ValidateDiscountPercent_RejectsInvalidValues(decimal invalidDiscount)
    {
        Assert.Throws<DomainValidationException>(() =>
            FinancialCalculator.ValidateDiscountPercent(invalidDiscount));
    }

    [Fact]
    public void FormatReceiptNumber_ProducesExact10DigitsWithBranchPrefix()
    {
        Assert.Equal("0010000001", FinancialCalculator.FormatReceiptNumber("001", 1));
        Assert.Equal("0420001234", FinancialCalculator.FormatReceiptNumber("042", 1234));
    }

    [Fact]
    public void DhakaClock_MidnightBoundary_ConvertsCorrectly()
    {
        // 2026-12-07 00:00:00+06:00 == 2026-12-06 18:00:00Z
        var (startUtc, endUtc) = DhakaClock.GetDhakaDayUtcRange(new DateOnly(2026, 12, 7));
        Assert.Equal(new DateTimeOffset(2026, 12, 6, 18, 0, 0, TimeSpan.Zero), startUtc);
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero), endUtc);

        // 2026-12-06 17:59:59Z is still 2026-12-06 23:59:59 in Dhaka
        Assert.Equal(
            new DateOnly(2026, 12, 6),
            DhakaClock.GetDhakaDate(new DateTimeOffset(2026, 12, 6, 17, 59, 59, TimeSpan.Zero)));
        // 2026-12-06 18:00:00Z is 2026-12-07 00:00:00 in Dhaka
        Assert.Equal(
            new DateOnly(2026, 12, 7),
            DhakaClock.GetDhakaDate(new DateTimeOffset(2026, 12, 6, 18, 0, 0, TimeSpan.Zero)));
    }
}
