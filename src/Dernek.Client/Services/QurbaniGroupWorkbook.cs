using ClosedXML.Excel;
using Dernek.Common.Enums;
using Dernek.Domain.Entities;

namespace Dernek.Client.Services;

internal static class QurbaniGroupWorkbook
{
    public static void Write(Stream destination, IReadOnlyList<QurbaniShareGroup> groups)
    {
        using var workbook = new XLWorkbook();
        var summary = workbook.Worksheets.Add("Gruplar");
        var shares = workbook.Worksheets.Add("Hisseler");

        WriteHeader(summary, ["Grup kodu", "Grup adı", "Hayvan türü", "Ülke", "Bölge", "Dönem", "Bağış kategorisi", "Kapasite", "Atanan hisse", "Boş hisse", "Durum", "Grup tutarı (TL)"]);
        WriteHeader(shares, ["Grup kodu", "Grup adı", "Bağışçı", "Belge numarası", "Atanan hisse", "Kesim durumu", "Hisse numaraları", "Pay tutarı (TL)"]);

        var groupRow = 2;
        var shareRow = 2;
        foreach (var group in groups.DistinctBy(g => g.Id))
        {
            var context = group.Members.FirstOrDefault()?.Record;
            var capacity = QurbaniShareGroup.CapacityFor(group.Species);
            var count = group.Members.Count;
            var locked = group.Members.Any(member => member.Record.SlaughterStatus == SlaughterStatus.SlaughterCompleted);

            WriteRow(summary, groupRow++, [
                group.Code, group.Name, group.Species == CampaignSpeciesKind.SmallLivestock ? "Küçükbaş" : "Büyükbaş",
                context?.Country ?? "", context?.Region ?? "",
                context is null ? "" : DisplayNames.Of(context.Period),
                context is null ? "" : DisplayNames.Of(context.QurbaniType),
                capacity, count, Math.Max(0, capacity - count),
                group.LinkedToField ? "Saha siparişine bağlı" : locked ? "Kesim tamamlandı" : count > capacity ? "Kapasite aşıldı" : count == capacity ? "Dolu" : "Açık",
                group.Members.Sum(m => m.AmountTry())
            ]);

            foreach (var allocation in group.Members.GroupBy(m => m.QurbaniRecordId)
                         .OrderBy(m => m.First().Record.DonorName).ThenBy(m => m.First().Record.CertificateNo))
            {
                var record = allocation.First().Record;
                WriteRow(shares, shareRow++, [
                    group.Code, group.Name, record.DonorName, record.CertificateNo,
                    allocation.Count(), DisplayNames.Of(record.SlaughterStatus),
                    string.Join(", ", allocation.Select(m => m.ShareNumber).Order()), allocation.Sum(m => m.AmountTry())
                ]);
            }
        }

        FormatSheet(summary, groupRow - 1, [40, 32, 16, 24, 30, 21, 22, 13, 17, 13, 26, 22]);
        FormatSheet(shares, shareRow - 1, [40, 32, 34, 22, 18, 24, 26, 22]);
        summary.Column(12).Style.NumberFormat.Format = "#,##0.00";
        shares.Column(8).Style.NumberFormat.Format = "#,##0.00";
        workbook.SaveAs(destination);
    }

    private static void WriteHeader(IXLWorksheet sheet, XLCellValue[] labels)
    {
        WriteRow(sheet, 1, labels);
        var header = sheet.Range(1, 1, 1, labels.Length);
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#183B60");
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Font.Bold = true;
        sheet.Row(1).Height = 21;
        sheet.SheetView.FreezeRows(1);
    }

    private static void WriteRow(IXLWorksheet sheet, int row, XLCellValue[] values)
    {
        for (var column = 0; column < values.Length; column++)
            sheet.Cell(row, column + 1).Value = values[column];
    }

    private static void FormatSheet(IXLWorksheet sheet, int lastRow, int[] widths)
    {
        for (var column = 0; column < widths.Length; column++)
            sheet.Column(column + 1).Width = widths[column];

        if (lastRow > 1)
            sheet.Range(1, 1, lastRow, widths.Length).SetAutoFilter();
    }
}
