using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestCaseMS.Data;
using TestCaseMS.Models;
using TestCaseMS.ViewModels;

namespace TestCaseMS.Controllers;

[Authorize]
public class TestingDashboardController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public TestingDashboardController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var isIntern = User.IsInRole("Intern");
        var userId = _userManager.GetUserId(User);
        var vm = await BuildViewModelAsync(userId, isIntern);
        return View(vm);
    }

    public async Task<IActionResult> ModulesPartial()
    {
        var isIntern = User.IsInRole("Intern");
        var userId = _userManager.GetUserId(User);
        var vm = await BuildViewModelAsync(userId, isIntern);
        return PartialView("_ModulesPartial", vm);
    }

    private async Task<TestingDashboardViewModel> BuildViewModelAsync(string? userId, bool isIntern)
    {
        var query = _db.TestingTasks
            .Include(t => t.Progress)
            .Include(t => t.IssueLogs)
            .Where(t => t.ReadyStatus != "Pending")
            .AsQueryable();

        if (isIntern)
        {
            query = query.Where(t => t.AssignedToId == userId || t.AssignedToId == null);
        }

        var tasks = await query.ToListAsync();

        // Hardcode parent module mapping base on the prompt requirements
        var parentModulesConfig = new Dictionary<string, string>
        {
            { "AKT", "Akuntansi" },
            { "AMS", "AMS" },
            { "KEP", "Kepesertaan" },
            { "MP", "MP" },
            { "DEP", "Deposito" },
            { "SER", "Sertifikat" },
            { "FIX", "Fixed Income" },
            { "KEU", "Keuangan" },
            { "LAP", "Laporan" },
            { "GenPHI", "Generate PHI" },
            { "GenSPI", "Generate SPI" },
            { "GenAMR", "Generate AMR" },
            { "OJK", "OJK" },
            { "BagiHasil", "Bagi Hasil" }
        };

        var vm = new TestingDashboardViewModel();

        // Rollup logic — sertakan task tanpa Progress (tampil sebagai 0 progress)
        var subGroups = tasks.GroupBy(t => t.SubModuleCode).ToList();

        var parentsDict = new Dictionary<string, ParentModuleProgress>();

        foreach (var parentKey in parentModulesConfig.Keys)
        {
            parentsDict[parentKey] = new ParentModuleProgress
            {
                Code = parentKey,
                Name = parentModulesConfig[parentKey]
            };
        }

        foreach (var sub in subGroups)
        {
            var code = sub.Key;
            var parentCode = code.Split('.')[0]; // e.g., AKT.SET -> AKT

            // If parent not in dict, put it under a generic parent or the code itself
            if (!parentsDict.ContainsKey(parentCode))
            {
                parentsDict[parentCode] = new ParentModuleProgress { Code = parentCode, Name = parentCode };
            }

            var subProg = new SubModuleProgress
            {
                Code = code,
                TotalTestCase = sub.Sum(x => x.Progress?.TotalTestCase ?? 0),
                OkCount       = sub.Sum(x => x.Progress?.OkCount ?? 0),
                NotOkCount    = sub.Sum(x => x.Progress?.NotOkCount ?? 0),
                BelumCount    = sub.Sum(x => x.Progress?.BelumDitestCount ?? 0),
                BugCount      = sub.Sum(x => x.IssueLogs?.Count ?? 0)
            };
            subProg.ProgressPercent = subProg.TotalTestCase > 0 ? Math.Round((double)subProg.OkCount / subProg.TotalTestCase * 100, 2) : 0;

            parentsDict[parentCode].SubModules.Add(subProg);
        }

        foreach (var parent in parentsDict.Values)
        {
            parent.TotalTestCase = parent.SubModules.Sum(s => s.TotalTestCase);
            parent.OkCount = parent.SubModules.Sum(s => s.OkCount);
            parent.BugCount = parent.SubModules.Sum(s => s.BugCount);
            parent.ProgressPercent = parent.TotalTestCase > 0 ? Math.Round((double)parent.OkCount / parent.TotalTestCase * 100, 2) : 0;

            if (parent.SubModules.Any())
            {
                vm.ParentModules.Add(parent);
            }
        }

        vm.TotalTestCase = vm.ParentModules.Sum(p => p.TotalTestCase);
        vm.TotalOk       = vm.ParentModules.Sum(p => p.OkCount);
        vm.TotalNotOk    = tasks.Sum(t => t.Progress?.NotOkCount ?? 0);
        vm.TotalBelum    = tasks.Sum(t => t.Progress?.BelumDitestCount ?? 0);
        vm.TotalBugCount = vm.ParentModules.Sum(p => p.BugCount);
        vm.OverallProgress = vm.TotalTestCase > 0 ? Math.Round((double)vm.TotalOk / vm.TotalTestCase * 100, 2) : 0;

        return vm;
    }
}
