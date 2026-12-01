using Edubase.Common.IO;
using Edubase.Services.Domain;
using Edubase.Services.Governors;
using Edubase.Web.UI.Areas.Governors.Models;
using Edubase.Web.UI.Helpers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

namespace Edubase.Web.UI.Areas.Governors.Controllers
{
    [Route("Governors/BulkUpdate")]
    [MvcAuthorizeRoles(AuthorizedRoles.CanBulkUpdateGovernors)]
    public class GovernorsBulkUpdateController : Controller
    {
        private const string WasSuccessfulKey = "GovernorsBulkUpdateWasSuccessful";
        private const string BadFileTypeKey = "GovernorsBulkUpdateBadFileType";
        private const string ErrorLogUrlKey = "GovernorsBulkUpdateErrorLogUrl";
        private const string ErrorLogNameKey = "GovernorsBulkUpdateErrorLogName";
        private const string ErrorsKey = "GovernorsBulkUpdateErrors";

        private readonly IGovernorsWriteService _governorsWriteService;
        private readonly IGovernorsReadService _governorsReadService;

        public GovernorsBulkUpdateController(
            IGovernorsWriteService governorsWriteService,
            IGovernorsReadService governorsReadService)
        {
            _governorsWriteService = governorsWriteService;
            _governorsReadService = governorsReadService;
        }

        [HttpGet("")]
        public IActionResult Index()
        {
            var vm = new GovernorsBulkUpdateViewModel
            {
                WasSuccessful = TempData[WasSuccessfulKey] != null,
                BadFileType = TempData[BadFileTypeKey] != null
            };

            if (TempData[ErrorLogUrlKey] is string errorLogUrl)
            {
                vm.ErrorLogDownload = new FileDownloadDto
                {
                    Url = errorLogUrl,
                    Name = TempData[ErrorLogNameKey] as string
                };
            }

            if (TempData[ErrorsKey] is string errorsJson)
            {
                var errors = JsonSerializer.Deserialize<Dictionary<string, string[]>>(errorsJson);
                if (errors != null)
                {
                    foreach (var error in errors)
                    {
                        foreach (var message in error.Value)
                        {
                            ModelState.AddModelError(error.Key, message);
                        }
                    }
                }
            }

            return View("Index", vm);
        }

        [HttpGet("DownloadTemplate")]
        public async Task<IActionResult> DownloadTemplate()
        {
            var uri = await _governorsReadService.GetGovernorBulkUpdateTemplateUri(User);
            return Redirect(uri);
        }

        [HttpPost("", Name = "GovernorsProcessBulkUpdate")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcessBulkUpdate(GovernorsBulkUpdateViewModel viewModel)
        {
            if (ModelState.IsValid)
            {
                var fileName = FileHelper.GetTempFileName(Path.GetExtension(viewModel.BulkFile.FileName));
                try
                {
                    using (var stream = new FileStream(fileName, FileMode.Create))
                    {
                        await viewModel.BulkFile.CopyToAsync(stream);
                    }

                    if (new FileInfo(fileName).Length > 1_000_000)
                    {
                        ModelState.AddModelError("BulkFile", "The file size is too large. Please use a file size smaller than 1MB");
                    }
                    else
                    {
                        var result = await _governorsWriteService.BulkUpdateValidateAsync(fileName, User);
                        if (result.Success.GetValueOrDefault())
                        {
                            var apiResponse = await _governorsWriteService.BulkUpdateProcessRequestAsync(result.Id, User);
                            viewModel.WasSuccessful = apiResponse.Success;

                            if (apiResponse.HasErrors)
                            {
                                ModelState.AddModelError("BulkFile", apiResponse.Errors[0].Message);
                            }
                        }
                        else
                        {
                            if (result.Errors?.Any() == true)
                            {
                                ModelState.AddModelError("BulkFile", result.Errors[0].Message);
                            }
                            else
                            {
                                ModelState.AddModelError("error-log", "Please download the error log to correct your data before resubmitting");
                                viewModel.ErrorLogDownload = result.ErrorLogFile;
                            }
                        }
                    }
                }
                finally
                {
                    System.IO.File.Delete(fileName);
                }
            }
            else
            {
                viewModel.BadFileType = true;
            }

            if (viewModel.WasSuccessful)
            {
                TempData[WasSuccessfulKey] = true;
            }

            if (viewModel.BadFileType)
            {
                TempData[BadFileTypeKey] = true;
            }

            if (viewModel.ErrorLogDownload != null)
            {
                TempData[ErrorLogUrlKey] = viewModel.ErrorLogDownload.Url;
                TempData[ErrorLogNameKey] = viewModel.ErrorLogDownload.Name;
            }

            var errors = ModelState
                .Where(x => x.Value.Errors.Count > 0)
                .ToDictionary(x => x.Key, x => x.Value.Errors.Select(error => error.ErrorMessage).ToArray());

            if (errors.Count > 0)
            {
                TempData[ErrorsKey] = JsonSerializer.Serialize(errors);
            }

            return RedirectToAction("Index");
        }
    }
}
