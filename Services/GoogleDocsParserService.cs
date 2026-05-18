using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Docs.v1;
using Google.Apis.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace TestCaseMS.Services;

// ── DTO yang dikirim ke frontend ──────────────────────────────────────────────
public class DocMenuItemDto
{
    public int    Level    { get; set; }  // 1 = H1, 2 = H2, 3 = H3, 4 = body/normal
    public string Text     { get; set; } = string.Empty;
    public string Heading  { get; set; } = string.Empty; // "HEADING_1", dst
    public List<DocMenuItemDto> Children { get; set; } = new();
}

public class DocOutlineDto
{
    public string         DocTitle { get; set; } = string.Empty;
    public string         DocId    { get; set; } = string.Empty;
    public string         DocUrl   { get; set; } = string.Empty;
    public List<DocMenuItemDto> Sections { get; set; } = new();  // flat list
    public List<DocMenuItemDto> Tree     { get; set; } = new();  // tree (H1 > H2 > H3)
    public bool           Success  { get; set; } = true;
    public string?        Error    { get; set; }
}

public class GoogleDocsParserService
{
    private readonly IConfiguration _config;
    private readonly ILogger<GoogleDocsParserService> _logger;

    public GoogleDocsParserService(IConfiguration config, ILogger<GoogleDocsParserService> logger)
    {
        _config = config;
        _logger = logger;
    }

    // ── Ekstrak Doc ID dari URL ───────────────────────────────────────────
    public string ExtractDocId(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return string.Empty;
        var m = Regex.Match(url, @"/d/([a-zA-Z0-9_-]+)");
        return m.Success ? m.Groups[1].Value : string.Empty;
    }

    // ── Baca outline dari Google Docs ─────────────────────────────────────
    public async Task<DocOutlineDto> ParseOutlineAsync(string docIdOrUrl)
    {
        var result = new DocOutlineDto();

        var docId = docIdOrUrl.Length < 60 ? docIdOrUrl : ExtractDocId(docIdOrUrl);
        result.DocId  = docId;
        result.DocUrl = $"https://docs.google.com/document/d/{docId}/preview";

        if (string.IsNullOrEmpty(docId))
        {
            result.Success = false;
            result.Error   = "ID dokumen tidak ditemukan dari URL.";
            return result;
        }

        var email      = _config["GoogleSheets:ServiceAccountEmail"];
        var privateKey = _config["GoogleSheets:PrivateKey"];

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(privateKey))
        {
            result.Success = false;
            result.Error   = "Kredensial Google belum dikonfigurasi.";
            return result;
        }

        try
        {
            privateKey = privateKey.Replace("\\n", "\n");

            var credential = new ServiceAccountCredential(
                new ServiceAccountCredential.Initializer(email)
                {
                    Scopes = new[] { DocsService.Scope.DocumentsReadonly }
                }.FromPrivateKey(privateKey));

            var service = new DocsService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName       = "InternHub QE"
            });

            var doc = await service.Documents.Get(docId).ExecuteAsync();

            result.DocTitle = doc.Title ?? "Dokumen";

            // ── Ambil semua paragraf dengan heading style ──────────────
            var flatItems = new List<DocMenuItemDto>();

            foreach (var element in doc.Body?.Content ?? new List<Google.Apis.Docs.v1.Data.StructuralElement>())
            {
                if (element.Paragraph == null) continue;
                var para = element.Paragraph;

                // Ambil teks dari semua run
                var text = string.Concat(
                    para.Elements?
                        .Where(e => e.TextRun != null)
                        .Select(e => e.TextRun!.Content ?? "")
                    ?? Enumerable.Empty<string>()
                ).Trim().TrimEnd('\n');

                if (string.IsNullOrWhiteSpace(text)) continue;

                var style = para.ParagraphStyle?.NamedStyleType ?? "NORMAL_TEXT";

                int level = style switch
                {
                    "HEADING_1" => 1,
                    "HEADING_2" => 2,
                    "HEADING_3" => 3,
                    "HEADING_4" => 4,
                    "HEADING_5" => 4,
                    "HEADING_6" => 4,
                    _ => 0
                };

                if (level == 0) continue; // skip normal text, hanya heading

                flatItems.Add(new DocMenuItemDto
                {
                    Level   = level,
                    Text    = text,
                    Heading = style
                });
            }

            result.Sections = flatItems;
            result.Tree     = BuildTree(flatItems);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Gagal parse Google Docs {DocId}", docId);
            result.Success = false;
            result.Error   = $"Gagal membaca dokumen: {ex.Message}. Pastikan dokumen dibagikan ke service account.";
        }

        return result;
    }

    // ── Bangun tree dari flat list ────────────────────────────────────────
    private static List<DocMenuItemDto> BuildTree(List<DocMenuItemDto> flat)
    {
        var roots = new List<DocMenuItemDto>();
        var stack = new Stack<DocMenuItemDto>();

        foreach (var item in flat)
        {
            var node = new DocMenuItemDto
            {
                Level   = item.Level,
                Text    = item.Text,
                Heading = item.Heading
            };

            // Pop stack sampai menemukan parent dengan level lebih kecil
            while (stack.Count > 0 && stack.Peek().Level >= node.Level)
                stack.Pop();

            if (stack.Count == 0)
                roots.Add(node);
            else
                stack.Peek().Children.Add(node);

            stack.Push(node);
        }

        return roots;
    }
}
