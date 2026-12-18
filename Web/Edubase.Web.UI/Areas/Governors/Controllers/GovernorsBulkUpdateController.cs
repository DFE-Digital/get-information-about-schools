using Edubase.Common.IO;
using Edubase.Services.Governors;
using Edubase.Web.UI.Areas.Governors.Models;
using Edubase.Web.UI.Areas.Governors.Models.Validators;
using Edubase.Web.UI.Helpers;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Edubase.Web.UI.Filters;

namespace Edubase.Web.UI.Areas.Governors.Controllers
{
    [Route("Governors/BulkUpdate"), MvcAuthorizeRoles(AuthorizedRoles.CanBulkUpdateGovernors)]
    [Microsoft.AspNetCore.Mvc.Area("Governors")]
    public class GovernorsBulkUpdateController : Controller
    {
        readonly IGovernorsWriteService _governorsWriteService;
        readonly IGovernorsReadService _governorsReadService;

        public GovernorsBulkUpdateController(IGovernorsWriteService governorsWriteService, IGovernorsReadService governorsReadService)
        {
            _governorsWriteService = governorsWriteService;
            _governorsReadService = governorsReadService;
        }

        [HttpGet, Route("", Name = "GovernorsBulkUpdate")]
        [HttpGet("Index", Order = 1)]
        public IActionResult Index()
        {
            return View("Index", new GovernorsBulkUpdateViewModel());
        }

        [HttpGet("DownloadTemplate")]
        public async Task<ActionResult> DownloadTemplate()
        {
            return Redirect(await _governorsReadService.GetGovernorBulkUpdateTemplateUri(User));
        }

        [HttpPost, Route("ProcessBulkUpdate", Name = "GovernorsProcessBulkUpdate"), ValidateAntiForgeryToken]
        public async Task<ActionResult> ProcessBulkUpdate(GovernorsBulkUpdateViewModel viewModel)
        {
            new GovernorsBulkUpdateViewModelValidator().Validate(viewModel).AddToModelState(ModelState, string.Empty);

            if (ModelState.IsValid)
            {
                var tempFilename = Path.GetTempFileName();
                await using (var targetStream = System.IO.File.Create(tempFilename))
                {
                    await viewModel.BulkFile.CopyToAsync(targetStream);
                }

                if (new FileInfo(tempFilename).Length > 1000000)
                {
                    ModelState.AddModelError("BulkFile", "The file size is too large. Please use a file size smaller than 1MB");
                }
                else
                {
                    var result = await _governorsWriteService.BulkUpdateValidateAsync(tempFilename, User);
                    if (result.Success.GetValueOrDefault())
                    {
                        var apiResponse = await _governorsWriteService.BulkUpdateProcessRequestAsync(result.Id, User);
                        viewModel.WasSuccessful = apiResponse.Success;
                        if (apiResponse.HasErrors) { ModelState.AddModelError("BulkFile", apiResponse.Errors[0].Message); }
                    }
                    else
                    {
                        if (result.Errors != null && result.Errors.Any())
                        {
                            ModelState.AddModelError("BulkFile", result.Errors[0].Message);
                        }
                        else
                        {
                            ModelState.AddModelError("error-log", "Please download the error log to correct your data before resubmitting");
                            viewModel.ErrorLogDownload = result.ErrorLogFile;
                        }
                    }
                    System.IO.File.Delete(tempFilename);
                }
            }
            else
            {
                viewModel.BadFileType = true;
            }

            return View("Index", viewModel);
        }
    }
}
