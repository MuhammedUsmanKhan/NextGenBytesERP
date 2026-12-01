namespace NextGenBytes.ERP.Domain.Payroll.Enums;

/// <summary>
/// Controls how unauthorized mid-shift exits, break overruns, or early departures are handled.
/// Missing or ambiguous punch sequences always require HR review regardless of this setting.
/// </summary>
public enum AbsenceHandlingMode
{
    RequireHrReview = 1,
    AutoDeduct = 2
}
