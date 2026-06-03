using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace TestCaseMS.Services;

public class GoogleSheetsService
{
    private readonly IConfiguration _config;
    private readonly ILogger<GoogleSheetsService> _logger;

    public GoogleSheetsService(IConfiguration config, ILogger<GoogleSheetsService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public string ExtractSpreadsheetId(string url)
    {
        var match = Regex.Match(url, @"/d/([a-zA-Z0-9-_]+)");
        return match.Success ? match.Groups[1].Value : string.Empty;
    }

    public async Task<(int Total, int Ok, int NotOk, int Belum)> ReadSheetProgressAsync(string spreadsheetId, string sheetName)
    {
        var serviceAccountEmail = _config["GoogleSheets:ServiceAccountEmail"];
        var privateKey = _config["GoogleSheets:PrivateKey"];

        if (string.IsNullOrEmpty(serviceAccountEmail) || string.IsNullOrEmpty(privateKey))
        {
            _logger.LogWarning("GoogleSheets credentials not configured. Returning dummy progress.");
            // Return dummy data if not configured so the app doesn't crash during demo
            return (10, 5, 2, 3);
        }

        try
        {
            privateKey = privateKey.Replace("\\n", "\n");

            var credential = new ServiceAccountCredential(new ServiceAccountCredential.Initializer(serviceAccountEmail)
            {
                Scopes = new[] { SheetsService.Scope.SpreadsheetsReadonly }
            }.FromPrivateKey(privateKey));

            var service = new SheetsService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = credential,
                ApplicationName = "InternHub QE Testing"
            });

            // Read columns A to I (A=0, I=8). We only need I for status, but it's safer to read the row
            var range = string.IsNullOrEmpty(sheetName) ? "A2:J" : $"'{sheetName}'!A2:J";
            var request = service.Spreadsheets.Values.Get(spreadsheetId, range);
            var response = await request.ExecuteAsync();

            int total = 0, ok = 0, notOk = 0, belum = 0;

            if (response.Values != null && response.Values.Count > 0)
            {
                var headerRow = response.Values[0];
                int statusColIndex = 5; // Default Column F

                // Auto-detect kolom status dari header (Baris 1)
                for (int i = 0; i < headerRow.Count; i++)
                {
                    var header = headerRow[i].ToString()?.ToLowerInvariant() ?? "";
                    if (header.Contains("status") || header.Contains("hasil") || header.Contains("result") || header.Contains("check"))
                    {
                        statusColIndex = i;
                        break;
                    }
                }

                // Mulai dari baris 2 (index 1) untuk menghitung data
                for (int r = 1; r < response.Values.Count; r++)
                {
                    var row = response.Values[r];
                    
                    // Skip jika baris benar-benar kosong (tidak ada title/skenario di kolom awal)
                    if (row.Count == 0 || (row.Count > 1 && string.IsNullOrWhiteSpace(row[1].ToString()))) continue;

                    total++; // Count as a test case
                    if (row.Count > statusColIndex)
                    {
                        var status = row[statusColIndex].ToString()?.Trim().ToUpperInvariant() ?? "";
                        if (status == "OK" || status == "OKE" || status == "TRUE" || status == "BENAR" || status == "PASS") ok++;
                        else if (status == "NOT OK" || status == "NOT OKE" || status == "FALSE" || status == "SALAH" || status == "FAIL" || status == "FAILED") notOk++;
                        else belum++;
                    }
                    else
                    {
                        belum++; // If column doesn't exist yet, it's not tested
                    }
                }
            }

            return (total, ok, notOk, belum);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to read Google Sheets {Id}", spreadsheetId);
            throw;
        }
    }
}
