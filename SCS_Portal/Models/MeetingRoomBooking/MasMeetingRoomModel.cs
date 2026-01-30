using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using SCS_Portal.Models.Base;
using SCS_Portal.Models.Enums;

namespace SCS_Portal.Models.MeetingRoomBooking
{
    [Table("MasMeetingRoom")]
    public class MasMeetingRoomModel : BaseModel
    {
        [Key]
        public int meeting_room_id { get; set; }
        public string meeting_room_name { get; set; } = string.Empty;
        public string? meeting_room_shortname { get; set; }
        public meeting_room_location_type meeting_room_location { get; set; }
        public int meeting_room_capacity { get; set; }
        public bool meeting_room_isactive { get; set; }
        public string meeting_room_image { get; set; } = string.Empty;
        public string? meeting_room_image2 { get; set; }
        public string? meeting_room_image3 { get; set; }
        public string? meeting_room_image4 { get; set; }
        public string? meeting_room_image5 { get; set; }

    }
}
