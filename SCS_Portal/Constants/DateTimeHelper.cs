namespace SCS_Portal.Constants
{
    public static class DateTimeHelper
    {
        /// <summary>
        /// Returns DateTime.Now with Unspecified kind for SQL Server compatibility
        /// </summary>
        public static DateTime NowUnspecified => DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

        /// <summary>
        /// Converts a DateTime to Unspecified kind for SQL Server compatibility
        /// </summary>
        public static DateTime ToUnspecified(DateTime dateTime) => DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified);
    }
}
