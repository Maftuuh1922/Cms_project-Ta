using System.IO;
using System.IO.Compression;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace TestCaseMS.Controllers
{
    public class ExtensionController : Controller
    {
        private readonly IWebHostEnvironment _env;

        public ExtensionController(IWebHostEnvironment env)
        {
            _env = env;
        }

        [HttpGet]
        public IActionResult Download()
        {
            var extensionPath = Path.Combine(_env.WebRootPath, "extension");
            if (!Directory.Exists(extensionPath))
            {
                return NotFound("Extension folder not found.");
            }

            using (var memoryStream = new MemoryStream())
            {
                using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
                {
                    var files = Directory.GetFiles(extensionPath);
                    foreach (var file in files)
                    {
                        var fileInfo = new FileInfo(file);
                        var entry = archive.CreateEntry(fileInfo.Name);
                        using (var entryStream = entry.Open())
                        using (var fileStream = fileInfo.OpenRead())
                        {
                            fileStream.CopyTo(entryStream);
                        }
                    }
                }
                
                return File(memoryStream.ToArray(), "application/zip", "qetracker-extension.zip");
            }
        }
    }
}
