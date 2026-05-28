using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace SCS_Portal.Services.StockCount.StockCountFG
{
    public class PreviewImportRow
    {
        public int rowNum { get; set; }
        public int Tag { get; set; }
        public string DefaultCode { get; set; } = "";
        public string partName { get; set; } = "";
        public bool partFound { get; set; }
        public string Location { get; set; } = "";
        public string Lot { get; set; } = "";
        public int Qty { get; set; }
        public int BoxQty { get; set; }
        public string PackageType { get; set; } = "";
        public string Size { get; set; } = "";
        public string Color { get; set; } = "";
        public string Sheet { get; set; } = "";
        public bool tagExists { get; set; }
        public int? Leftover { get; set; }
    }

    public partial class StockCountFGService
    {
        public async Task<(bool success, List<PreviewImportRow>? rows, string message)> PreviewImportAsync(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return (false, null, "No file uploaded.");

            var parsed = new List<StockCountImportRow>();
            try
            {
                using var stream = file.OpenReadStream();
                using var wb = new XLWorkbook(stream);

                foreach (var (sheetName, prefix) in new[] { ("FG", "FG"), ("PT", "PT") })
                {
                    if (!wb.Worksheets.Contains(sheetName)) continue;
                    var ws = wb.Worksheet(sheetName);

                    foreach (var row in ws.RowsUsed().Skip(1))
                    {
                        var partCodeStr = row.Cell(1).GetString().Trim();
                        if (!int.TryParse(partCodeStr, out var partCode)) continue;

                        var tagCell = row.Cell(11);
                        var tag = tagCell.TryGetValue<int>(out var ti) ? ti
                               : tagCell.TryGetValue<double>(out var td) ? (int)td : 0;
                        if (tag == 0) continue;

                        static int GetInt(IXLCell c) =>
                            c.TryGetValue<int>(out var i) ? i :
                            c.TryGetValue<double>(out var d) ? (int)d : 0;

                        var leftoverRaw = row.Cell(12);
                        int? leftover = leftoverRaw.TryGetValue<int>(out var li) ? li
                                      : leftoverRaw.TryGetValue<double>(out var ld) ? (int)ld
                                      : null;

                        parsed.Add(new StockCountImportRow
                        {
                            Tag         = tag,
                            DefaultCode = $"{prefix}-{partCode:D7}",
                            Location    = row.Cell(3).GetString().Trim(),
                            Lot         = row.Cell(4).GetString().Trim(),
                            BoxQty      = GetInt(row.Cell(5)),
                            Qty         = GetInt(row.Cell(6)),
                            PackageType = row.Cell(8).GetString().Trim(),
                            Size        = row.Cell(9).GetString().Trim(),
                            Color       = row.Cell(10).GetString().Trim(),
                            Sheet       = sheetName,
                            Leftover    = leftover
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                return (false, null, $"Failed to read file: {ex.Message}");
            }

            if (parsed.Count == 0)
                return (false, null, "No valid rows found in file.");

            var allTags = parsed.Select(r => r.Tag).Distinct().ToList();
            var existingTags = (await _s1context.TrnStockCount
                .Where(r => r.stock_count_tag.HasValue && allTags.Contains(r.stock_count_tag!.Value))
                .Select(r => r.stock_count_tag!.Value)
                .ToListAsync()).ToHashSet();

            var codes     = parsed.Select(r => r.DefaultCode).Distinct().ToList();
            var partNames = await BatchFetchPartNamesAsync(codes);

            var rows = parsed.Select((r, i) => new PreviewImportRow
            {
                rowNum      = i + 1,
                Tag         = r.Tag,
                DefaultCode = r.DefaultCode,
                partName    = partNames.GetValueOrDefault(r.DefaultCode, ""),
                partFound   = partNames.ContainsKey(r.DefaultCode),
                Location    = r.Location,
                Lot         = r.Lot,
                Qty         = r.Qty,
                BoxQty      = r.BoxQty,
                PackageType = r.PackageType,
                Size        = r.Size,
                Color       = r.Color,
                Sheet       = r.Sheet,
                tagExists   = existingTags.Contains(r.Tag),
                Leftover    = r.Leftover
            }).ToList();

            return (true, rows, "");
        }
    }

    public class StockCountImportRow
    {
        public int    Tag         { get; set; }
        public string DefaultCode { get; set; } = "";
        public string PartName    { get; set; } = "";
        public string Location    { get; set; } = "";
        public string Lot         { get; set; } = "";
        public int    Qty         { get; set; }
        public int    BoxQty      { get; set; }
        public string PackageType { get; set; } = "";
        public string Size        { get; set; } = "";
        public string Color       { get; set; } = "";
        public string Sheet       { get; set; } = "";
        public int?   Leftover    { get; set; }
    }
}
