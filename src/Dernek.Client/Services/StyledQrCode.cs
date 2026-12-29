using System.Text;
using QRCoder;

namespace Dernek.Client.Services;

public static class StyledQrCode
{
    public static string Render(string payload)
    {
        const int quietZone = 4; // QRCoder includes the quiet zone in ModuleMatrix.
        const int finderSize = 7;
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        var matrix = data.ModuleMatrix;
        var size = matrix.Count;
        var firstFinderEnd = quietZone + finderSize;
        var lastFinderStart = size - quietZone - finderSize;
        var svg = new StringBuilder();
        svg.Append($"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {size} {size}" width="320" height="320"><rect width="{size}" height="{size}" fill="#fff"/><defs><rect id="module" x=".06" y=".06" width=".88" height=".88" rx=".24"/></defs><g fill="#131313">""");
        for (var y = quietZone; y < size - quietZone; y++)
        {
            for (var x = quietZone; x < size - quietZone; x++)
            {
                // The three finder patterns are drawn separately as uninterrupted rings.
                var inFinder = y < firstFinderEnd && (x < firstFinderEnd || x >= lastFinderStart)
                    || y >= lastFinderStart && x < firstFinderEnd;
                if (matrix[y][x] && !inFinder)
                    svg.Append($"""<use href="#module" x="{x}" y="{y}"/>""");
            }
        }
        svg.Append("</g>");
        AppendFinder(quietZone, quietZone);
        AppendFinder(lastFinderStart, quietZone);
        AppendFinder(quietZone, lastFinderStart);
        return svg.Append("</svg>").ToString();

        void AppendFinder(int x, int y) =>
            svg.Append($"""<g transform="translate({x} {y})"><rect width="7" height="7" rx="1.38" fill="#131313"/><rect x="1" y="1" width="5" height="5" rx=".8" fill="#fff"/><rect x="2" y="2" width="3" height="3" rx=".72" fill="#075985"/></g>""");
    }
}
