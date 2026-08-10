namespace SCS_Portal.Services.ServiceInterfaces
{
    // Company non-working days, sourced from Tiger HR (TAM_Holiday) plus the weekend rule.
    // Shared across domains — anything that should not run/notify on a day off uses this.
    public interface IHolidayService
    {
        // True when the date has a TAM_Holiday row (public/company holiday only — weekends excluded).
        bool IsHoliday(DateOnly date);

        // True when the company does not work that day: Saturday, Sunday, or a TAM_Holiday date.
        bool IsDayOff(DateOnly date);

        // Reason the date is a day off ("เสาร์-อาทิตย์" or the Thai holiday note), null on a working day.
        string? GetDayOffReason(DateOnly date);
    }
}
