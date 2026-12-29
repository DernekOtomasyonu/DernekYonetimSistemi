using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace Dernek.Client.Components.Shared;

internal static class GridPdf
{
    private const string Font = "Noto Sans";

    static GridPdf()
    {
        GlobalFontSettings.FontResolver = new ReportFontResolver();
    }

    public static void Write<T>(Stream target, string title, UiGridSchema<T> schema, IEnumerable<T> rows, bool english)
    {
        var columns = schema.Columns.Where(column => column.ExportValue is not null).ToArray();
        var culture = CultureInfo.GetCultureInfo(english ? "en-GB" : "tr-TR");
        var document = new Document();
        document.Info.Title = title;
        document.Styles[StyleNames.Normal]!.Font.Name = Font;
        document.Styles[StyleNames.Normal]!.Font.Size = 9;
        var section = document.AddSection();
        section.PageSetup.Orientation = Orientation.Landscape;
        section.PageSetup.PageFormat = columns.Length > 9 ? PageFormat.A3 : PageFormat.A4;
        section.PageSetup.LeftMargin = section.PageSetup.RightMargin = Unit.FromPoint(30);
        section.PageSetup.TopMargin = section.PageSetup.BottomMargin = Unit.FromPoint(30);
        var heading = section.AddParagraph(title);
        heading.Format.Font.Size = 16;
        heading.Format.SpaceAfter = Unit.FromPoint(12);
        var footer = section.Footers.Primary.AddParagraph();
        footer.Format.Alignment = ParagraphAlignment.Right;
        footer.AddPageField();

        var table = section.AddTable();
        table.Borders.Color = Color.FromRgb(204, 212, 222);
        table.Borders.Width = Unit.FromPoint(.4);
        var pageWidth = section.PageSetup.PageFormat == PageFormat.A3 ? 1190d : 841d;
        foreach (var column in columns)
            table.AddColumn(Unit.FromPoint((pageWidth - 60) / columns.Length));

        var header = table.AddRow();
        header.HeadingFormat = true;
        header.TopPadding = header.BottomPadding = Unit.FromPoint(5);
        header.Shading.Color = Color.FromRgb(230, 239, 251);
        for (var i = 0; i < columns.Length; i++)
            header.Cells[i].AddParagraph(columns[i].Label);

        foreach (var item in rows)
        {
            var row = table.AddRow();
            row.TopPadding = row.BottomPadding = Unit.FromPoint(4);
            for (var i = 0; i < columns.Length; i++)
            {
                var value = Convert.ToString(columns[i].ExportValue!(item), culture) ?? "";
                row.Cells[i].AddParagraph(value);
            }
        }

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        pdf.Save(target, closeStream: false);
    }

    private sealed class ReportFontResolver : IFontResolver
    {
        public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) => new(Font);

        public byte[] GetFont(string faceName)
        {
            using var resource = typeof(GridPdf).Assembly.GetManifestResourceStream("NotoSans-Regular.ttf")!;
            using var buffer = new MemoryStream();
            resource.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
}
