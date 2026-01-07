namespace SCS_Portal.Models.Base
{
    public abstract class BaseModel
    {
        public string? created_by { get; set; }
        public DateTime created_date { get; set; }
        public string? modified_by { get; set; }
        public DateTime? modified_date { get; set; }
    }
}
