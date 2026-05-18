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

            if (response.Values != null)
            {
                foreach (var row in response.Values)
                {
                    total++; // Count every row as a test case
                    if (row.Count > 8)
                    {
                        var status = row[8].ToString()?.Trim().ToUpperInvariant() ?? "";
                        if (status == "OK") ok++;
                        else if (status == "NOT OK") notOk++;
                        else belum++;
                    }
                    else
                    {
                        belum++; // If column I doesn't exist yet, it's not tested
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
