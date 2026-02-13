using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models;
using SCS_Portal.Models.CarBooking;
using SCS_Portal.Models.Enums;
using SCS_Portal.Models.MeetingRoomBooking;
using SCS_Portal.Models.ScrapRecorder;

namespace SCS_Portal.Data
{
    public class S1DigitalizeDBContext : DbContext
    {
        public S1DigitalizeDBContext(DbContextOptions<S1DigitalizeDBContext> options) : base(options)
        {
        }
        // Meeting Room Booking
        public DbSet<MasMeetingRoomModel> MasMeetingRoom { get; set; }
        public DbSet<MasEquipmentModel> MasEquipment { get; set; }
        public DbSet<TrnBookingModel> TrnBooking { get; set; }
        // Car Booking
        public DbSet<MasCarModel> MasCar { get; set; }
        public DbSet<TrnCarBookingModel> TrnCarBooking { get; set; }
        public DbSet<MasAuthorizeModel> MasAuthorize { get; set; }
        public DbSet<MasMapWorkCenterModel> MasMapWorkCenter { get; set; }
        public DbSet<MasScrapReasonModel> MasScrapReason { get; set; }
        public DbSet<TrnScrapModel> TrnScrap { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Convert enum to string when saving to database
            modelBuilder.Entity<MasMeetingRoomModel>()
                .Property(e => e.meeting_room_location)
                .HasConversion<string>();

            modelBuilder.Entity<TrnBookingModel>()
                .Property(e => e.booking_request_status)
                .HasConversion<string>();

            modelBuilder.Entity<TrnBookingModel>()
                .Property(e => e.booking_visitor_group)
                .HasConversion<string>();

            modelBuilder.Entity<MasCarModel>()
                .Property(e => e.car_transmission)
                .HasConversion<string>();

            modelBuilder.Entity<MasCarModel>()
                .Property(e => e.car_fuel_type)
                .HasConversion<string>();

            modelBuilder.Entity<MasCarModel>()
                .Property(e => e.car_category)
                .HasConversion<string>();

            modelBuilder.Entity<TrnCarBookingModel>()
                .Property(e => e.car_booking_request_status)
                .HasConversion<string>();

            modelBuilder.Entity<TrnScrapModel>()
                 .Property(e => e.scrap_category)
                 .HasConversion<string>();

            modelBuilder.Entity<TrnScrapModel>()
                .Property(e => e.scrap_status)
                .HasConversion<string>();

            modelBuilder.Entity<MasMapWorkCenterModel>()
                .Property(e => e.map_work_center_dept)
                .HasConversion<string>();

            modelBuilder.Entity<MasScrapReasonModel>()
                .Property(e => e.scrap_reason_dept)
                .HasConversion<string>();

            modelBuilder.Entity<MasScrapReasonModel>()
                .Property(e => e.scrap_reason_category)
                .HasConversion<string>();
        }


    }
}
