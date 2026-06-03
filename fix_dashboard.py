import re

with open('Views/Home/Dashboard.cshtml', 'r', encoding='utf-8') as f:
    content = f.read()

content = content.replace('TestCaseMS.Models.InternTask', 'TestCaseMS.Models.TestingTask')
content = content.replace('TestCaseMS.Models.TaskStatus s', 'double? pct')
content = content.replace('=> s switch', '=> pct switch')
content = content.replace('TestCaseMS.Models.TaskStatus.Done        =>', '>= 100        =>')
content = content.replace('TestCaseMS.Models.TaskStatus.OnProgress  =>', '> 0  =>')
content = content.replace('TestCaseMS.Models.TaskStatus.NeedsReview =>', '_ =>')
content = content.replace('TestCaseMS.Models.TaskStatus.Revision    =>', '_ =>')
content = content.replace('@StatusCss(t.Status)', '@StatusCss(t.Progress?.ProgressPercent)')
content = content.replace('@StatusLabel(t.Status)', '@StatusLabel(t.Progress?.ProgressPercent)')
content = content.replace('asp-controller="Tasks" asp-action="Details" asp-route-id="@t.Id"', 'href="@(isAdmin ? \\"/TestingTask/Detail/\\" + t.Id : \\"/MyTask/Detail/\\" + t.Id)"')
content = content.replace('asp-controller="Tasks" asp-action="Details" asp-route-id="@nearestDeadline.Id"', 'href="@(isAdmin ? \\"/TestingTask/Detail/\\" + nearestDeadline.Id : \\"/MyTask/Detail/\\" + nearestDeadline.Id)"')
content = content.replace('asp-controller="Tasks" asp-action="Create"', 'asp-controller="TestingTask" asp-action="Create"')
content = content.replace('asp-controller="Tasks" asp-action="Index"', 'href="@(isAdmin ? \\"/TestingTask\\" : \\"/MyTask\\")"')
content = content.replace('window.location.href=\'@Url.Action("Details", "Tasks", new {id = t.Id})\'', 'window.location.href=(isAdmin ? \\"/TestingTask/Detail/\\" + t.Id : \\"/MyTask/Detail/\\" + t.Id)')

with open('Views/Home/Dashboard.cshtml', 'w', encoding='utf-8') as f:
    f.write(content)
print("Done")
