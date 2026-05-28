namespace SCS_Portal.Constants
{
    public static class AppConstants
    {
        public const string CarBookingSystem = "Car Booking System";
        public const string MeetingRoomBookingSystem = "Meeting Room Booking System";

        public static class Positions
        {
            public const string Leader = "Leader";
            public const string Manager = "Manager";
            public const string Supervisor = "Supervisor";
        }

        public static class Departments
        {
            public const string GA = "General Administration";
        }

        // Matches seeded role_id values in MasRole table
        public static class RoleIds
        {
            public const int Admin = 1;
            public const int GA = 2;
            public const int Approver = 3;
            public const int ScrapChecker = 4;
        }

        public static class CacheKeys
        {
            public const string TigerHRDeptMap = "TigerHR_NameDeptMap";
        }
    }
}
