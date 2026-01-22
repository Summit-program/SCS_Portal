// File: /Helpers/ExportToExcel.cs
// Install NuGet: Install-Package ClosedXML

using ClosedXML.Excel;
using System.IO;
using SCS_Portal.Models;

namespace SCS_Portal.Helpers
{
    public static class ExportToExcel
    {
        public static byte[] GenerateDashboardExcel(DashboardData data)
        {
            using (var workbook = new XLWorkbook())
            {
                // ===== SUMMARY SHEET =====
                var summarySheet = workbook.Worksheets.Add("Summary");
                CreateSummarySheet(summarySheet, data);

                // ===== ROOM BOOKINGS SHEET =====
                var roomSheet = workbook.Worksheets.Add("Room Bookings");
                CreateRoomBookingsSheet(roomSheet, data.RecentRoomBookings);

                // ===== CAR BOOKINGS SHEET =====
                var carSheet = workbook.Worksheets.Add("Car Bookings");
                CreateCarBookingsSheet(carSheet, data.RecentCarBookings);

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return stream.ToArray();
                }
            }
        }

        private static void CreateSummarySheet(IXLWorksheet ws, DashboardData data)
        {
            int row = 1;

            // Title
            ws.Cell(row, 1).Value = "Dashboard Report - S1 Digitalize";
            ws.Cell(row, 1).Style.Font.FontSize = 16;
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Range(row, 1, row, 6).Merge();
            ws.Range(row, 1, row, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Range(row, 1, row, 6).Style.Fill.BackgroundColor = XLColor.FromArgb(59, 130, 246);
            ws.Range(row, 1, row, 6).Style.Font.FontColor = XLColor.White;
            row += 2;

            ws.Cell(row, 1).Value = $"Generated: {DateTime.Now:dddd, MMMM dd, yyyy HH:mm}";
            ws.Cell(row, 1).Style.Font.Italic = true;
            ws.Range(row, 1, row, 6).Merge();
            ws.Range(row, 1, row, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row += 2;

            // ===== KEY STATISTICS =====
            ws.Cell(row, 1).Value = "KEY STATISTICS";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 1).Style.Font.FontSize = 12;
            ws.Range(row, 1, row, 4).Merge();
            ws.Range(row, 1, row, 4).Style.Fill.BackgroundColor = XLColor.LightGray;
            row++;

            // Headers
            AddHeaderCell(ws, row, 1, "Room Bookings Today");
            AddHeaderCell(ws, row, 2, "Car Bookings Today");
            AddHeaderCell(ws, row, 3, "Active Now");
            AddHeaderCell(ws, row, 4, "Pending Approvals");
            row++;

            // Values
            ws.Cell(row, 1).Value = data.TodayRoomBookings;
            ws.Cell(row, 2).Value = data.TodayCarBookings;
            ws.Cell(row, 3).Value = data.ActiveBookings;
            ws.Cell(row, 4).Value = data.PendingApprovals;
            ws.Range(row, 1, row, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row += 2;

            // ===== KPI METRICS =====
            ws.Cell(row, 1).Value = "KPI METRICS";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 1).Style.Font.FontSize = 12;
            ws.Range(row, 1, row, 6).Merge();
            ws.Range(row, 1, row, 6).Style.Fill.BackgroundColor = XLColor.LightGray;
            row++;

            // Headers
            AddHeaderCell(ws, row, 1, "Room Occupancy (30d)");
            AddHeaderCell(ws, row, 2, "Avg Room Duration");
            AddHeaderCell(ws, row, 3, "Room Cancellation");
            AddHeaderCell(ws, row, 4, "Car Utilization (30d)");
            AddHeaderCell(ws, row, 5, "Avg Car Duration");
            AddHeaderCell(ws, row, 6, "Car Cancellation");
            row++;

            // Values
            ws.Cell(row, 1).Value = $"{data.OccupancyRate}%";
            ws.Cell(row, 2).Value = $"{data.AvgMeetingDuration} hrs";
            ws.Cell(row, 3).Value = $"{data.CancellationRate}%";
            ws.Cell(row, 4).Value = $"{data.CarUtilizationRate}%";
            ws.Cell(row, 5).Value = $"{data.AvgCarBookingDuration} hrs";
            ws.Cell(row, 6).Value = $"{data.CarCancellationRate}%";
            ws.Range(row, 1, row, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row += 2;

            // ===== AVAILABILITY =====
            ws.Cell(row, 1).Value = "CURRENT AVAILABILITY";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 1).Style.Font.FontSize = 12;
            ws.Range(row, 1, row, 8).Merge();
            ws.Range(row, 1, row, 8).Style.Fill.BackgroundColor = XLColor.LightGray;
            row++;

            // Headers
            AddHeaderCell(ws, row, 1, "Occupied Rooms");
            AddHeaderCell(ws, row, 2, "Available Rooms");
            AddHeaderCell(ws, row, 3, "Total Rooms");
            AddHeaderCell(ws, row, 4, "Reserved Rooms");
            AddHeaderCell(ws, row, 5, "Cars In Use");
            AddHeaderCell(ws, row, 6, "Available Cars");
            AddHeaderCell(ws, row, 7, "Total Cars");
            AddHeaderCell(ws, row, 8, "Reserved Cars");
            row++;

            // Values
            ws.Cell(row, 1).Value = data.OccupiedRooms;
            ws.Cell(row, 2).Value = data.AvailableRooms;
            ws.Cell(row, 3).Value = data.TotalRooms;
            ws.Cell(row, 4).Value = data.ReservedRooms;
            ws.Cell(row, 5).Value = data.UsedCars;
            ws.Cell(row, 6).Value = data.AvailableCars;
            ws.Cell(row, 7).Value = data.TotalCars;
            ws.Cell(row, 8).Value = data.ReservedCars;
            ws.Range(row, 1, row, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            // Auto-fit columns
            ws.Columns().AdjustToContents();
        }

        private static void CreateRoomBookingsSheet(IXLWorksheet ws, List<RoomBookingData> bookings)
        {
            int row = 1;

            // Title
            ws.Cell(row, 1).Value = "Room Bookings";
            ws.Cell(row, 1).Style.Font.FontSize = 14;
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Range(row, 1, row, 7).Merge();
            ws.Range(row, 1, row, 7).Style.Fill.BackgroundColor = XLColor.FromArgb(59, 130, 246);
            ws.Range(row, 1, row, 7).Style.Font.FontColor = XLColor.White;
            ws.Range(row, 1, row, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row += 2;

            // Headers
            AddHeaderCell(ws, row, 1, "Booking ID");
            AddHeaderCell(ws, row, 2, "Title");
            AddHeaderCell(ws, row, 3, "Room");
            AddHeaderCell(ws, row, 4, "From Date");
            AddHeaderCell(ws, row, 5, "To Date");
            AddHeaderCell(ws, row, 6, "Participants");
            AddHeaderCell(ws, row, 7, "Status");
            row++;

            // Data
            if (bookings != null && bookings.Count > 0)
            {
                foreach (var booking in bookings)
                {
                    ws.Cell(row, 1).Value = booking.BookingId;
                    ws.Cell(row, 2).Value = booking.Title;
                    ws.Cell(row, 3).Value = booking.RoomName;
                    ws.Cell(row, 4).Value = booking.FromDate.ToString("yyyy-MM-dd HH:mm");
                    ws.Cell(row, 5).Value = booking.ToDate.ToString("yyyy-MM-dd HH:mm");
                    ws.Cell(row, 6).Value = booking.Participants;
                    ws.Cell(row, 7).Value = booking.Status;

                    // Status color coding
                    var statusCell = ws.Cell(row, 7);
                    FormatStatusCell(statusCell, booking.Status);

                    row++;
                }
            }
            else
            {
                ws.Cell(row, 1).Value = "No data available";
                ws.Range(row, 1, row, 7).Merge();
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }

            // Auto-fit columns
            ws.Columns().AdjustToContents();
        }

        private static void CreateCarBookingsSheet(IXLWorksheet ws, List<CarBookingData> bookings)
        {
            int row = 1;

            // Title
            ws.Cell(row, 1).Value = "Car Bookings";
            ws.Cell(row, 1).Style.Font.FontSize = 14;
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Range(row, 1, row, 8).Merge();
            ws.Range(row, 1, row, 8).Style.Fill.BackgroundColor = XLColor.FromArgb(16, 185, 129);
            ws.Range(row, 1, row, 8).Style.Font.FontColor = XLColor.White;
            ws.Range(row, 1, row, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row += 2;

            // Headers
            AddHeaderCell(ws, row, 1, "Booking ID");
            AddHeaderCell(ws, row, 2, "Title");
            AddHeaderCell(ws, row, 3, "Car Make");
            AddHeaderCell(ws, row, 4, "Car Model");
            AddHeaderCell(ws, row, 5, "License Plate");
            AddHeaderCell(ws, row, 6, "From Date");
            AddHeaderCell(ws, row, 7, "To Date");
            AddHeaderCell(ws, row, 8, "Reason");
            AddHeaderCell(ws, row, 9, "Status");
            row++;

            // Data
            if (bookings != null && bookings.Count > 0)
            {
                foreach (var booking in bookings)
                {
                    ws.Cell(row, 1).Value = booking.BookingId;
                    ws.Cell(row, 2).Value = booking.Title;
                    ws.Cell(row, 3).Value = booking.CarMake;
                    ws.Cell(row, 4).Value = booking.CarModel;
                    ws.Cell(row, 5).Value = booking.CarPlate;
                    ws.Cell(row, 6).Value = booking.FromDate.ToString("yyyy-MM-dd HH:mm");
                    ws.Cell(row, 7).Value = booking.ToDate.ToString("yyyy-MM-dd HH:mm");
                    ws.Cell(row, 8).Value = booking.Reason ?? "-";
                    ws.Cell(row, 9).Value = booking.Status;

                    // Status color coding
                    var statusCell = ws.Cell(row, 9);
                    FormatStatusCell(statusCell, booking.Status);

                    row++;
                }
            }
            else
            {
                ws.Cell(row, 1).Value = "No data available";
                ws.Range(row, 1, row, 9).Merge();
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }

            // Auto-fit columns
            ws.Columns().AdjustToContents();
        }

        private static void AddHeaderCell(IXLWorksheet ws, int row, int col, string text)
        {
            var cell = ws.Cell(row, col);
            cell.Value = text;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromArgb(229, 231, 235);
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        private static void FormatStatusCell(IXLCell cell, string status)
        {
            switch (status.ToLower())
            {
                case "approved":
                    cell.Style.Fill.BackgroundColor = XLColor.FromArgb(209, 250, 229);
                    cell.Style.Font.FontColor = XLColor.FromArgb(5, 150, 105);
                    break;
                case "pending":
                    cell.Style.Fill.BackgroundColor = XLColor.FromArgb(254, 243, 199);
                    cell.Style.Font.FontColor = XLColor.FromArgb(217, 119, 6);
                    break;
                case "rejected":
                    cell.Style.Fill.BackgroundColor = XLColor.FromArgb(254, 226, 226);
                    cell.Style.Font.FontColor = XLColor.FromArgb(220, 38, 38);
                    break;
                case "canceled":
                    cell.Style.Fill.BackgroundColor = XLColor.FromArgb(243, 244, 246);
                    cell.Style.Font.FontColor = XLColor.FromArgb(107, 114, 128);
                    break;
            }
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }
    }
}