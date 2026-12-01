using System.Threading.Tasks;
using Edubase.Services.Governors;
using Edubase.Web.UI.Areas.Governors.Controllers;
using Edubase.Web.UI.Areas.Governors.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;
using Xunit;

namespace Edubase.Web.UIUnitTests.Controllers
{
    public class GovernorsBulkUpdateControllerTests
    {
        [Fact]
        public async Task ProcessBulkUpdate_TransfersValidationErrorsWithoutStoringTheUploadModel()
        {
            var controller = new GovernorsBulkUpdateController(
                Mock.Of<IGovernorsWriteService>(),
                Mock.Of<IGovernorsReadService>())
            {
                TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>())
            };
            controller.ModelState.AddModelError("BulkFile", "Please upload a file.");

            var result = await controller.ProcessBulkUpdate(new GovernorsBulkUpdateViewModel());

            Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(result).ActionName);
            Assert.All(controller.TempData.Values, value => Assert.True(value is string or bool));

            controller.ModelState.Clear();
            var indexResult = Assert.IsType<ViewResult>(controller.Index());
            var model = Assert.IsType<GovernorsBulkUpdateViewModel>(indexResult.Model);

            Assert.True(model.BadFileType);
            Assert.Equal("Please upload a file.", Assert.Single(controller.ModelState["BulkFile"].Errors).ErrorMessage);
        }

        [Fact]
        public void Index_RestoresErrorLogDownloadFromSimpleTempDataValues()
        {
            var controller = new GovernorsBulkUpdateController(
                Mock.Of<IGovernorsWriteService>(),
                Mock.Of<IGovernorsReadService>())
            {
                TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>())
            };
            controller.TempData["GovernorsBulkUpdateErrorLogUrl"] = "https://example.com/error-log?id=123";
            controller.TempData["GovernorsBulkUpdateErrorLogName"] = "Error log";

            var result = Assert.IsType<ViewResult>(controller.Index());
            var model = Assert.IsType<GovernorsBulkUpdateViewModel>(result.Model);

            Assert.Equal("https://example.com/error-log?id=123", model.ErrorLogDownload.Url);
            Assert.Equal("Error log", model.ErrorLogDownload.Name);
        }
    }
}
