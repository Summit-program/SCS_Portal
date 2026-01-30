using ClosedXML.Excel;
using System.Reflection;

namespace SCS_Portal.Helpers
{
    public class ExcelSheetConfig<T>
    {
        public string SheetName { get; set; } = "Sheet";
        public List<T> Data { get; set; } = new();
        public List<ExcelColumn<T>>? Columns { get; set; }
    }

    public class ExcelColumn<T>
    {
        public string Header { get; set; } = string.Empty;
        public Func<T, object?> Value { get; set; } = _ => null;
        public bool IsStatus { get; set; }
    }

    public static class ExcelExportHelper
    {
        public static byte[] Generate(string title, params object[] sheetConfigs)
        {
            using var workbook = new XLWorkbook();

            foreach (var config in sheetConfigs)
            {
                var configType = config.GetType();
                var genericArg = configType.GetGenericArguments()[0];

                var method = typeof(ExcelExportHelper)
                    .GetMethod(nameof(AddSheet), BindingFlags.NonPublic | BindingFlags.Static)!
                    .MakeGenericMethod(genericArg);

                method.Invoke(null, new object[] { workbook, config, title });
            }

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        private static void AddSheet<T>(XLWorkbook workbook, ExcelSheetConfig<T> config, string title)
        {
            var ws = workbook.Worksheets.Add(config.SheetName);
            var columns = config.Columns ?? BuildAutoColumns<T>();
            int row = 1;

            // Title row
            ws.Cell(row, 1).Value = $"{title} - {config.SheetName}";
            ws.Cell(row, 1).Style.Font.FontSize = 14;
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Range(row, 1, row, columns.Count).Merge();
            ws.Range(row, 1, row, columns.Count).Style.Fill.BackgroundColor = XLColor.FromArgb(59, 130, 246);
            ws.Range(row, 1, row, columns.Count).Style.Font.FontColor = XLColor.White;
            ws.Range(row, 1, row, columns.Count).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row += 2;

            // Header row
            for (int c = 0; c < columns.Count; c++)
            {
                var cell = ws.Cell(row, c + 1);
                cell.Value = columns[c].Header;
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromArgb(229, 231, 235);
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            }
            row++;

            // Data rows
            if (config.Data.Count == 0)
            {
                ws.Cell(row, 1).Value = "No data available";
                ws.Range(row, 1, row, columns.Count).Merge();
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }
            else
            {
                foreach (var item in config.Data)
                {
                    for (int c = 0; c < columns.Count; c++)
                    {
                        var val = columns[c].Value(item);
                        var cell = ws.Cell(row, c + 1);

                        if (val is int intVal)
                            cell.Value = intVal;
                        else if (val is decimal decVal)
                            cell.Value = decVal;
                        else if (val is double dblVal)
                            cell.Value = dblVal;
                        else
                            cell.Value = val?.ToString() ?? "";

                        if (columns[c].IsStatus)
                            FormatStatusCell(cell, val?.ToString() ?? "");
                    }
                    row++;
                }
            }

            ws.Columns().AdjustToContents();
        }

        private static List<ExcelColumn<T>> BuildAutoColumns<T>()
        {
            return typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => !IsComplexType(p.PropertyType))
                .Select(p => new ExcelColumn<T>
                {
                    Header = SplitCamelCase(p.Name),
                    Value = item => p.GetValue(item),
                    IsStatus = p.Name.Equals("Status", StringComparison.OrdinalIgnoreCase)
                })
                .ToList();
        }

        private static bool IsComplexType(Type type)
        {
            var underlying = Nullable.GetUnderlyingType(type) ?? type;
            if (underlying == typeof(string)) return false;
            if (underlying.IsPrimitive || underlying == typeof(decimal) || underlying == typeof(DateTime) || underlying == typeof(DateOnly))
                return false;
            if (underlying.IsEnum) return false;
            return true;
        }

        private static string SplitCamelCase(string input)
        {
            return string.Concat(input.Select((c, i) =>
                i > 0 && char.IsUpper(c) && !char.IsUpper(input[i - 1]) ? " " + c : c.ToString()));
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
