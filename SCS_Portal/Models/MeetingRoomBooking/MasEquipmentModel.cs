using SCS_Portal.Models.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SCS_Portal.Models.MeetingRoomBooking
{
    [Table("MasEquipment")]
    public class MasEquipmentModel : BaseModel
    {
        [Key]
        public int equipment_id { get; set; }

        [ForeignKey("MasMeetingRoom")]
        public int meeting_room_id { get; set; }
        public string equipment_name { get; set; } = string.Empty;
        public int? quantity { get; set; }
        public string? remark { get; set; }
        public string? equipment_image { get; set; }
        }
}
