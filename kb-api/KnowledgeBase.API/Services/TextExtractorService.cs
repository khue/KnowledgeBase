using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using ExcelDataReader;

namespace KnowledgeBase.API.Services;

/// <summary>
/// Extracts plain text from all supported file types.
/// NuGet packages required:
///   dotnet add package PdfPig
///   dotnet add package DocumentFormat.OpenXml
///   dotnet add package ExcelDataReader
///   dotnet add package ExcelDataReader.DataSet
/// </summary>
public class TextExtractorService
{
    public async Task<string> ExtractAsync(string filePath)
    {
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        return ext switch
        {
            ".txt" or ".md" or ".csv" or ".xml"
            or ".ps1" or ".psx" or ".log" or ".json"
                => await File.ReadAllTextAsync(filePath),
            ".pdf"          => ExtractPdf(filePath),
            ".docx"         => ExtractDocx(filePath),
            ".xls" or ".xlsx" => ExtractExcel(filePath),
            _ => throw new NotSupportedException($"Extension '{ext}' is not supported.")
        };
    }

    // -------------------------------------------------------------------------
    // PDF via PdfPig
    // -------------------------------------------------------------------------
    private static string ExtractPdf(string filePath)
    {
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(filePath);
        var sb = new StringBuilder();
        foreach (var page in pdf.GetPages())
        {
            foreach (var word in page.GetWords())
                sb.Append(word.Text).Append(' ');
            sb.AppendLine();
        }
        return sb.ToString();
    }

    // -------------------------------------------------------------------------
    // DOCX via DocumentFormat.OpenXml
    // -------------------------------------------------------------------------
    private static string ExtractDocx(string filePath)
    {
        using var doc = WordprocessingDocument.Open(filePath, false);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body is null) return "";

        var sb = new StringBuilder();
        foreach (var para in body.Elements<DocumentFormat.OpenXml.Wordprocessing.Paragraph>())
        {
            var text = para.InnerText.Trim();
            if (!string.IsNullOrEmpty(text))
                sb.AppendLine(text);
        }
        return sb.ToString();
    }

    // -------------------------------------------------------------------------
    // XLS / XLSX via ExcelDataReader  — preserves sheet names as context
    // -------------------------------------------------------------------------
    private static string ExtractExcel(string filePath)
    {
        // Required for non-Windows or for .xls support
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

        using var stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = ExcelReaderFactory.CreateReader(stream);

        var sb = new StringBuilder();

        do
        {
            var sheetName = reader.Name ?? "Sheet";
            sb.AppendLine($"[Sheet: {sheetName}]");

            // First row as header
            var headers = new List<string>();
            bool firstRow = true;

            while (reader.Read())
            {
                var cells = Enumerable.Range(0, reader.FieldCount)
                    .Select(i => reader.IsDBNull(i) ? "" : reader.GetValue(i)?.ToString() ?? "")
                    .ToList();

                if (firstRow)
                {
                    headers = cells;
                    // Write header row
                    sb.AppendLine(string.Join(" | ", headers));
                    firstRow = false;
                }
                else
                {
                    // Skip fully empty rows
                    if (cells.All(string.IsNullOrWhiteSpace)) continue;

                    // Write as "Header: Value" pairs for better semantic context
                    var pairs = headers
                        .Zip(cells, (h, v) => string.IsNullOrWhiteSpace(v) ? null : $"{h}: {v}")
                        .Where(p => p != null);

                    sb.AppendLine(string.Join(" | ", pairs));
                }
            }

            sb.AppendLine(); // blank line between sheets
        }
        while (reader.NextResult());

        return sb.ToString();
    }
}
