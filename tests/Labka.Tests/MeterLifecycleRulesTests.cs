using Labka.Models;
using Labka.Services;
using Xunit;

namespace Labka.Tests;

public sealed class MeterLifecycleRulesTests
{
    [Theory]
    [InlineData(0, false, false, "invalid_planned_days")]
    [InlineData(1, true, false, null)]
    [InlineData(14, true, false, null)]
    [InlineData(30, true, false, null)]
    [InlineData(31, true, true, null)]
    [InlineData(90, true, true, null)]
    [InlineData(91, false, false, "invalid_planned_days")]
    public void EvaluateSuspend_ChecksBoundariesWarningsAndRejections(
        int plannedDays,
        bool expectedAllowed,
        bool expectedWarning,
        string? expectedErrorCode)
    {
        var result = MeterLifecycleRules.EvaluateSuspend(
            MeterStatus.Active,
            actNumber: "ACT-2026-01",
            reason: "Планова метрологічна повірка",
            plannedDays: plannedDays);

        Assert.Equal(expectedAllowed, result.Allowed);
        Assert.Equal(expectedErrorCode, result.ErrorCode);
        Assert.Equal(expectedWarning, result.Warning is not null);
    }

    [Theory]
    [InlineData(MeterStatus.Suspended, "already_suspended")]
    [InlineData(MeterStatus.Decommissioned, "meter_decommissioned")]
    public void EvaluateSuspend_RejectsInvalidStatus(MeterStatus status, string expectedCode)
    {
        var result = MeterLifecycleRules.EvaluateSuspend(status, "ACT-2026-01", "Повірка", 14);

        Assert.False(result.Allowed);
        Assert.Equal(expectedCode, result.ErrorCode);
    }

    [Theory]
    [InlineData("", "Повірка", "invalid_act_number")]
    [InlineData("A1", "Повірка", "invalid_act_number")]
    [InlineData("ACT-2026-01", "", "invalid_reason")]
    public void EvaluateSuspend_RejectsInvalidActOrReason(
        string actNumber,
        string reason,
        string expectedCode)
    {
        var result = MeterLifecycleRules.EvaluateSuspend(MeterStatus.Active, actNumber, reason, 14);

        Assert.False(result.Allowed);
        Assert.Equal(expectedCode, result.ErrorCode);
    }

    [Fact]
    public void EvaluateRestore_AllowsOnlySuspendedMeterWithValidAct()
    {
        var ok = MeterLifecycleRules.EvaluateRestore(MeterStatus.Suspended, "ACT-2026-02", "Повірку завершено");
        Assert.True(ok.Allowed);
        Assert.Null(ok.ErrorCode);
        Assert.Null(ok.Warning);

        var fromActive = MeterLifecycleRules.EvaluateRestore(MeterStatus.Active, "ACT-2026-02", "Повірку завершено");
        Assert.False(fromActive.Allowed);
        Assert.Equal("not_suspended", fromActive.ErrorCode);

        var fromDecommissioned = MeterLifecycleRules.EvaluateRestore(MeterStatus.Decommissioned, "ACT-2026-02", "Повірку завершено");
        Assert.False(fromDecommissioned.Allowed);
        Assert.Equal("meter_decommissioned", fromDecommissioned.ErrorCode);
    }
}
