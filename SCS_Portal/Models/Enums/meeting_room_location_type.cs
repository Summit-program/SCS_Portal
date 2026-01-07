using NpgsqlTypes;

namespace SCS_Portal.Models.Enums
{
    public enum meeting_room_location_type
    {
        [PgName("Office")]
        Office,

        [PgName("Production")]
        Production
    }
}
