using Labka.Models;

namespace Labka.Services;

public sealed record LifecycleRuleResult(
    bool Allowed,
    string? ErrorCode,
    string? ErrorMessage,
    string? Warning
);

public static class MeterLifecycleRules
{
    public const int MinPlannedDays = 1;
    public const int StandardMaxDays = 30;
    public const int AbsoluteMaxDays = 90;

    public static LifecycleRuleResult EvaluateSuspend(
        MeterStatus currentStatus,
        string? actNumber,
        string? reason,
        int plannedDays)
    {
        if (currentStatus == MeterStatus.Decommissioned)
        {
            return new LifecycleRuleResult(
                false,
                "meter_decommissioned",
                "Виведений з експлуатації лічильник не можна призупинити на повірку.",
                null);
        }

        if (currentStatus == MeterStatus.Suspended)
        {
            return new LifecycleRuleResult(
                false,
                "already_suspended",
                "Лічильник уже перебуває в стані тимчасового призупинення (Suspended).",
                null);
        }

        var actValidation = ValidateActAndReason(actNumber, reason);
        if (actValidation is not null)
        {
            return actValidation;
        }

        if (plannedDays < MinPlannedDays || plannedDays > AbsoluteMaxDays)
        {
            return new LifecycleRuleResult(
                false,
                "invalid_planned_days",
                $"Плановий термін повірки має становити від {MinPlannedDays} до {AbsoluteMaxDays} днів.",
                null);
        }

        string? warning = plannedDays > StandardMaxDays
            ? $"Увага: плановий термін повірки ({plannedDays} дн.) перевищує стандартні {StandardMaxDays} днів."
            : null;

        return new LifecycleRuleResult(true, null, null, warning);
    }

    public static LifecycleRuleResult EvaluateRestore(
        MeterStatus currentStatus,
        string? actNumber,
        string? reason)
    {
        if (currentStatus == MeterStatus.Decommissioned)
        {
            return new LifecycleRuleResult(
                false,
                "meter_decommissioned",
                "Виведений з експлуатації лічильник не можна відновити.",
                null);
        }

        if (currentStatus != MeterStatus.Suspended)
        {
            return new LifecycleRuleResult(
                false,
                "not_suspended",
                "Відновити можна лише лічильник, що перебуває в стані призупинення (Suspended).",
                null);
        }

        var actValidation = ValidateActAndReason(actNumber, reason);
        if (actValidation is not null)
        {
            return actValidation;
        }

        return new LifecycleRuleResult(true, null, null, null);
    }

    private static LifecycleRuleResult? ValidateActAndReason(string? actNumber, string? reason)
    {
        var trimmedAct = actNumber?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedAct) || trimmedAct.Length < 3 || trimmedAct.Length > 32)
        {
            return new LifecycleRuleResult(
                false,
                "invalid_act_number",
                "Номер акта повірки має містити від 3 до 32 символів.",
                null);
        }

        var trimmedReason = reason?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason) || trimmedReason.Length > 250)
        {
            return new LifecycleRuleResult(
                false,
                "invalid_reason",
                "Причина операції не може бути порожньою або перевищувати 250 символів.",
                null);
        }

        return null;
    }
}
