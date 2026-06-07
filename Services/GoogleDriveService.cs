using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace TestCaseMS.Services;

public class DriveFileDto
{
    public string Id       { get; set; } = string.Empty;
    public string Name     { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public string WebUrl   { get; set; } = string.Empty;  // buka di browser
    public string EmbedUrl { get; set; } = string.Empty;  // embed iframe
    public string IconUrl  { get; set; } = string.Empty;
    public string FileType { get; set; } = string.Empty;  // Docs, Sheets, Word, PDF, dst
    public long   Size     { get; set; }
    public string Modified { get; set; } = string.Empty;
}

public class GoogleDriveService
{
    private readonly IConfiguration _config;
    private readonly ILogger<GoogleDriveService> _logger;

    public GoogleDriveService(IConfiguration config, ILogger<GoogleDriveService> logger)
    {
        _config = config;
        _logger = logger;
    }

    /// <summary>Ekstrak folder ID dari berbagai format URL Google Drive.</summary>
    public string ExtractFolderId(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return string.Empty;
        // https://drive.google.com/drive/folders/FOLDER_ID
        // https://drive.google.com/drive/u/0/folders/FOLDER_ID
        var m = Regex.Match(url, @"folders/([a-zA-Z0-9_-]+)");
        if (m.Success) return m.Groups[1].Value;
        // kalau langsung ID
        m = Regex.Match(url, @"^([a-zA-Z0-9_-]{25,})$");
        return m.Success ? m.Groups[1].Value : string.Empty;
    }

    /// <summary>List semua file (bukan subfolder) di dalam folder Google Drive.</summary>
    public async Task<List<DriveFileDto>> ListFilesAsync(string folderId)
    {
        var email     = _config["GoogleSheets:ServiceAccountEmail"];
        var privateKey= _config["GoogleSheets:PrivateKey"];

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(privateKey))
        {
            _logger.LogWarning("Google credentials tidak dikonfigurasi.");
            return new();
        }

        privateKey = privateKey.Replace("\\n", "\n");

        var credential = new ServiceAccountCredential(
            new ServiceAccountCredential.Initializer(email)
            {
                Scopes = new[]
                {
                    DriveService.Scope.Drive, // Required to copy/convert files
                    DriveService.Scope.DriveMetadataReadonly
                }
            }.FromPrivateKey(privateKey));

        var service = new DriveService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName       = "InternHub QE"
        });

        var resultFiles = new List<Google.Apis.Drive.v3.Data.File>();
        await FetchFilesRecursiveAsync(service, folderId, resultFiles);

        var files  = new List<DriveFileDto>();

        foreach (var f in resultFiles)
        {
            files.Add(new DriveFileDto
            {
                Id       = f.Id,
                Name     = f.Name,
                MimeType = f.MimeType ?? "",
                WebUrl   = f.WebViewLink ?? $"https://drive.google.com/file/d/{f.Id}/view",
                EmbedUrl = BuildEmbedUrl(f.Id, f.MimeType ?? "", f.WebViewLink ?? ""),
                IconUrl  = f.IconLink ?? "",
                FileType = GetFileType(f.MimeType ?? ""),
                Size     = f.Size ?? 0,
                Modified = f.ModifiedTimeDateTimeOffset?.ToString("dd MMM yyyy") ?? ""
            });
        }

        return files;
    }

    private async Task FetchFilesRecursiveAsync(DriveService service, string currentFolderId, List<Google.Apis.Drive.v3.Data.File> resultFiles)
    {
        string? pageToken = null;
        do
        {
            var request = service.Files.List();
            request.Q = $"'{currentFolderId}' in parents and trashed = false";
            request.Fields = "nextPageToken, files(id,name,mimeType,webViewLink,iconLink,size,modifiedTime)";
            request.PageSize = 100;
            request.PageToken = pageToken;
            request.SupportsAllDrives = true;
            request.IncludeItemsFromAllDrives = true;

            var result = await request.ExecuteAsync();
            if (result.Files != null)
            {
                foreach (var f in result.Files)
                {
                    if (f.MimeType == "application/vnd.google-apps.folder")
                    {
                        // Rekursif ke dalam subfolder
                        await FetchFilesRecursiveAsync(service, f.Id, resultFiles);
                    }
                    else
                    {
                        resultFiles.Add(f);
                    }
                }
            }
            pageToken = result.NextPageToken;
        } while (pageToken != null);
    }

    /// <summary>
    /// Converts an Excel file to Google Sheets format by copying it and returning the new file's WebUrl.
    /// </summary>
    public async Task<string?> ConvertExcelToGoogleSheetsAsync(string fileId, string fileName, string parentFolderId)
    {
        var email = _config["GoogleSheets:ServiceAccountEmail"];
        var privateKey = _config["GoogleSheets:PrivateKey"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(privateKey)) return null;

        privateKey = privateKey.Replace("\\n", "\n");
        var credential = new ServiceAccountCredential(
            new ServiceAccountCredential.Initializer(email)
            {
                Scopes = new[] { DriveService.Scope.Drive }
            }.FromPrivateKey(privateKey));

        var service = new DriveService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "InternHub QE"
        });

        var newFile = new Google.Apis.Drive.v3.Data.File
        {
            Name = fileName.Replace(".xlsx", "").Replace(".xls", ""),
            MimeType = "application/vnd.google-apps.spreadsheet",
            Parents = new List<string> { parentFolderId }
        };

        var request = service.Files.Copy(newFile, fileId);
        request.Fields = "id, name, mimeType, webViewLink";
        var result = await request.ExecuteAsync();
        
        return result.WebViewLink ?? $"https://docs.google.com/spreadsheets/d/{result.Id}/edit";
    }

    /// <summary>
    /// Uploads a local IFormFile directly to Google Drive as a Google Sheet, sets permissions to anyone-writer, and returns the URL.
    /// </summary>
    public async Task<string?> UploadExcelAndConvertToSheetsAsync(Microsoft.AspNetCore.Http.IFormFile file, string parentFolderId)
    {
        var email = _config["GoogleSheets:ServiceAccountEmail"];
        var privateKey = _config["GoogleSheets:PrivateKey"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(privateKey)) return null;

        privateKey = privateKey.Replace("\\n", "\n");
        var credential = new ServiceAccountCredential(
            new ServiceAccountCredential.Initializer(email)
            {
                Scopes = new[] { DriveService.Scope.Drive }
            }.FromPrivateKey(privateKey));

        var service = new DriveService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "InternHub QE"
        });

        var fileMetadata = new Google.Apis.Drive.v3.Data.File()
        {
            Name = file.FileName.Replace(".xlsx", "").Replace(".xls", "").Replace(".csv", ""),
            MimeType = "application/vnd.google-apps.spreadsheet",
            Parents = new List<string> { parentFolderId }
        };

        Google.Apis.Drive.v3.Data.File? resultFile = null;

        using (var stream = file.OpenReadStream())
        {
            var request = service.Files.Create(fileMetadata, stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            request.Fields = "id, webViewLink";
            request.SupportsAllDrives = true;
            var uploadProgress = await request.UploadAsync();
            if (uploadProgress.Status == Google.Apis.Upload.UploadStatus.Failed)
            {
                throw new Exception("Upload failed: " + uploadProgress.Exception.Message);
            }
            resultFile = request.ResponseBody;
        }

        // Set permission so anyone with the link can edit (so interns can check boxes)
        var permission = new Google.Apis.Drive.v3.Data.Permission
        {
            Type = "anyone",
            Role = "writer"
        };
        var permRequest = service.Permissions.Create(permission, resultFile.Id);
        permRequest.SupportsAllDrives = true;
        await permRequest.ExecuteAsync();

        return resultFile.WebViewLink ?? $"https://docs.google.com/spreadsheets/d/{resultFile.Id}/edit";
    }

    /// <summary>
    /// Uploads a generic file to Google Drive and returns the web view link.
    /// </summary>
    public async Task<string?> UploadFileToDriveAsync(Microsoft.AspNetCore.Http.IFormFile file, string parentFolderId)
    {
        var email = _config["GoogleSheets:ServiceAccountEmail"];
        var privateKey = _config["GoogleSheets:PrivateKey"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(privateKey)) return null;

        privateKey = privateKey.Replace("\\n", "\n");
        var credential = new ServiceAccountCredential(
            new ServiceAccountCredential.Initializer(email)
            {
                Scopes = new[] { DriveService.Scope.Drive }
            }.FromPrivateKey(privateKey));

        var service = new DriveService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "InternHub QE"
        });

        var fileMetadata = new Google.Apis.Drive.v3.Data.File()
        {
            Name = file.FileName,
            Parents = new List<string> { parentFolderId }
        };

        Google.Apis.Drive.v3.Data.File? resultFile = null;

        using (var stream = file.OpenReadStream())
        {
            var request = service.Files.Create(fileMetadata, stream, file.ContentType);
            request.Fields = "id, webViewLink";
            request.SupportsAllDrives = true;
            var uploadProgress = await request.UploadAsync();
            if (uploadProgress.Status == Google.Apis.Upload.UploadStatus.Failed)
            {
                throw new Exception("Upload failed: " + uploadProgress.Exception.Message);
            }
            resultFile = request.ResponseBody;
        }

        // Set permission so anyone with the link can view it
        var permission = new Google.Apis.Drive.v3.Data.Permission
        {
            Type = "anyone",
            Role = "reader"
        };
        var permRequest = service.Permissions.Create(permission, resultFile.Id);
        permRequest.SupportsAllDrives = true;
        await permRequest.ExecuteAsync();

        return resultFile.WebViewLink;
    }

    // ── Helpers ──────────────────────────────────────────────────────────
    private static string BuildEmbedUrl(string id, string mime, string webUrl)
    {
        return mime switch
        {
            "application/vnd.google-apps.document"     => $"https://docs.google.com/document/d/{id}/preview",
            "application/vnd.google-apps.spreadsheet"  => $"https://docs.google.com/spreadsheets/d/{id}/preview",
            "application/vnd.google-apps.presentation" => $"https://docs.google.com/presentation/d/{id}/preview",
            "application/pdf"                          => $"https://drive.google.com/file/d/{id}/preview",
            _ when mime.StartsWith("image/")           => $"https://drive.google.com/file/d/{id}/preview",
            _ => webUrl
        };
    }

    private static string GetFileType(string mime) => mime switch
    {
        "application/vnd.google-apps.document"                                                        => "Google Docs",
        "application/vnd.google-apps.spreadsheet"                                                     => "Google Sheets",
        "application/vnd.google-apps.presentation"                                                    => "Google Slides",
        "application/pdf"                                                                             => "PDF",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document"                     => "Word",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"                          => "Excel",
        "application/vnd.ms-excel"                                                                    => "Excel",
        "text/csv"                                                                                    => "Excel",
        "application/vnd.openxmlformats-officedocument.presentationml.presentation"                  => "PowerPoint",
        _ when mime.StartsWith("image/")                                                              => "Image",
        _ when mime.StartsWith("video/")                                                              => "Video",
        _ => "File"
    };
}
