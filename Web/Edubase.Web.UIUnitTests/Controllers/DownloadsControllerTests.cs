using System;
using System.Security.Principal;
using System.Threading.Tasks;
using Edubase.Services.Domain;
using Edubase.Services.Downloads;
using Edubase.Services.Establishments;
using Edubase.Services.Groups.Downloads;
using Edubase.Web.UI.Controllers;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Microsoft.AspNetCore.Http;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Xunit;

namespace Edubase.Web.UIUnitTests.Controllers
{
    public class DownloadsControllerTests
    {
        private readonly DownloadsController _controller;
        private readonly Mock<IDownloadsService> _downloadsServiceMock;
        private readonly Mock<IEstablishmentReadService> _establishmentReadServiceMock;
        private readonly Mock<IGroupDownloadService> _groupDownloadServiceMock;

        public DownloadsControllerTests()
        {
            _downloadsServiceMock = new Mock<IDownloadsService>();
            _establishmentReadServiceMock = new Mock<IEstablishmentReadService>();
            _groupDownloadServiceMock = new Mock<IGroupDownloadService>();

            _controller = new DownloadsController(
                _downloadsServiceMock.Object,
                _establishmentReadServiceMock.Object,
                _groupDownloadServiceMock.Object
            );
        }

        [Fact]
        public async Task RequestScheduledExtract_Redirect_WithApiResultsDto()
        {
            var testEid = 123;
            var expectedGuid = Guid.NewGuid();
            var apiResultDtoJson = $"{{ \"Value\": \"{expectedGuid}\" }}";

            _downloadsServiceMock
                .Setup(x => x.GenerateScheduledExtractAsync(It.IsAny<int>(), It.IsAny<IPrincipal>()))
                .ReturnsAsync(apiResultDtoJson);

            _controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

            var result = await _controller.RequestScheduledExtract(testEid);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal(nameof(DownloadsController.DownloadGenerated), redirectResult.ActionName);
            Assert.NotNull(redirectResult.RouteValues);
            Assert.Equal(expectedGuid, (Guid)redirectResult.RouteValues["id"]);
        }

        [Fact]
        public async Task RequestScheduledExtract_Redirect_WithProgressDto()
        {
            var testEid = 123;
            var expectedId = Guid.NewGuid();
            var progressDto = new ProgressDto { FileLocationUri = $"file://download?id={expectedId}" };
            var progressDtoJson = JsonConvert.SerializeObject(
                progressDto,
                new JsonSerializerSettings { ContractResolver = new CamelCasePropertyNamesContractResolver() });

            _downloadsServiceMock
                .Setup(x => x.GenerateScheduledExtractAsync(testEid, It.IsAny<IPrincipal>()))
                .ReturnsAsync(progressDtoJson);

            _controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

            var result = await _controller.RequestScheduledExtract(testEid);

            var redirectResult = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal(nameof(DownloadsController.DownloadGenerated), redirectResult.ActionName);
            Assert.NotNull(redirectResult.RouteValues);
            Assert.Equal(expectedId, (Guid)redirectResult.RouteValues["id"]);
            Assert.Equal(true, (bool)redirectResult.RouteValues["isExtract"]);
        }
    }
}
