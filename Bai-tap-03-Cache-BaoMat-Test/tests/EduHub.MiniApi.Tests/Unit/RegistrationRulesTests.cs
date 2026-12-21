using EduHub.MiniApi.Rules;

namespace EduHub.MiniApi.Tests.Unit;

/// <summary>3.1: unit tests for the pure rules in RegistrationRules (no database, no HTTP).</summary>
public class RegistrationRulesTests
{
    // Example (given): one [Fact] written with the AAA pattern.
    [Fact]
    public void HasSeat_KhoaConCho_TraTrue()
    {
        // Arrange
        const int capacity = 30;
        const int active = 10;

        // Act
        var result = RegistrationRules.HasSeat(capacity, active);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void HasSeat_KhoaDaDay_TraFalse()
    {
        var result = RegistrationRules.HasSeat(capacity: 2, activeCount: 2);

        Assert.False(result);
    }

    [Theory]
    [InlineData(2, 1, true)]   // capacity - 1
    [InlineData(2, 2, false)]  // capacity
    [InlineData(2, 3, false)]  // more than capacity
    [InlineData(0, 0, false)]  // zero capacity
    public void HasSeat_TaiCacBien_TraKetQuaDung(int capacity, int activeCount, bool expected)
    {
        var result = RegistrationRules.HasSeat(capacity, activeCount);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void CanChangeStatus_DaHuyKhongTheDoi_TraFalse()
    {
        Assert.False(RegistrationRules.CanChangeStatus("cancelled", "confirmed"));
        Assert.False(RegistrationRules.CanChangeStatus("cancelled", "pending"));
    }

    [Theory]
    [InlineData("pending", "confirmed", true)]
    [InlineData("pending", "cancelled", true)]
    [InlineData("confirmed", "cancelled", true)]
    [InlineData("confirmed", "pending", false)]
    [InlineData("cancelled", "confirmed", false)]
    [InlineData("cancelled", "pending", false)]
    [InlineData("pending", "pending", false)]
    [InlineData("confirmed", "confirmed", false)]
    [InlineData("cancelled", "cancelled", false)]
    public void CanChangeStatus_CacChuyenTrangThai_TraKetQuaDung(string from, string to, bool expected)
    {
        var result = RegistrationRules.CanChangeStatus(from, to);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("confirmed", true)]
    [InlineData("cancelled", true)]
    [InlineData("Confirmed", false)]
    [InlineData("CANCELLED", false)]
    [InlineData("pending", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void IsValidTargetStatus_CacGiaTriDauVao_TraKetQuaDung(string? status, bool expected)
    {
        var result = RegistrationRules.IsValidTargetStatus(status);

        Assert.Equal(expected, result);
    }
}
