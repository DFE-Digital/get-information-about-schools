using System.IO;
using System.Security.Principal;
using System.Threading.Tasks;
using Edubase.Services.Domain;
using Edubase.Services.Governors;
using Edubase.Services.Governors.Models;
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

        [Fact]
        public async Task ProcessBulkUpdate_WithUploadedFileValidatesAndDeletesTemporaryFile()
        {
            var context = new DefaultHttpContext();
            var writeService = new Mock<IGovernorsWriteService>();
            string uploadedPath = null;
            writeService.Setup(x => x.BulkUpdateValidateAsync(It.IsAny<string>(), It.IsAny<IPrincipal>()))
                .Callback<string, IPrincipal>((path, _) =>
                {
                    uploadedPath = path;
                    Assert.Equal(4, new FileInfo(path).Length);
                })
                .ReturnsAsync(new GovernorBulkUpdateValidationResult
                {
                    Success = false,
                    ErrorLogFile = new FileDownloadDto { Url = "https://example.com/error-log?id=123", Name = "Error log" }
                });

            var controller = new GovernorsBulkUpdateController(writeService.Object, Mock.Of<IGovernorsReadService>())
            {
                ControllerContext = new ControllerContext { HttpContext = context },
                TempData = new TempDataDictionary(context, Mock.Of<ITempDataProvider>())
            };
            var upload = new FormFile(new MemoryStream(new byte[] { 1, 2, 3, 4 }), 0, 4, "BulkFile", "governors.xlsx");

            await controller.ProcessBulkUpdate(new GovernorsBulkUpdateViewModel { BulkFile = upload });

            writeService.Verify(x => x.BulkUpdateValidateAsync(It.IsAny<string>(), It.IsAny<IPrincipal>()), Times.Once);
            Assert.False(File.Exists(uploadedPath));
        }
    }
}
