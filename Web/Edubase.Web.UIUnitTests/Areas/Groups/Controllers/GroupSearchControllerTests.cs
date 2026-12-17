using System;
using System.Collections.Generic;
using System.Security.Principal;
using System.Threading.Tasks;
using Edubase.Services.Domain;
using Edubase.Services.Groups;
using Edubase.Services.Groups.Downloads;
using Edubase.Services.Groups.Models;
using Edubase.Services.Groups.Search;
using Edubase.Services.Lookup;
using Edubase.Web.UI.Areas.Groups.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace Edubase.Web.UI.Areas.Groups.Controllers.UnitTests
{
    public class GroupSearchControllerTests
    {
        private readonly Mock<IGroupReadService> groupReadService = new Mock<IGroupReadService>(MockBehavior.Strict);
        private readonly Mock<ICachedLookupService> lookupService = new Mock<ICachedLookupService>(MockBehavior.Strict);
        private readonly GenericPrincipal principal = new GenericPrincipal(new GenericIdentity("bob"), new[] { "superhuman" });
        private readonly GroupSearchController controller;

        public GroupSearchControllerTests()
        {
            lookupService.Setup(x => x.GroupTypesGetAllAsync()).ReturnsAsync(Array.Empty<LookupDto>());
            lookupService.Setup(x => x.GroupStatusesGetAllAsync()).ReturnsAsync(Array.Empty<LookupDto>());

            var downloadService = new Mock<IGroupDownloadService>(MockBehavior.Strict);
            controller = new GroupSearchController(groupReadService.Object, downloadService.Object, lookupService.Object)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = principal }
                }
            };
        }

        [Fact]
        public async Task GroupSearch_Index_ReturnsAllGroupsByDefault()
        {
            groupReadService.Setup(x => x.SearchAsync(It.IsAny<GroupSearchPayload>(), principal))
                .ReturnsAsync(new ApiPagedResult<SearchGroupDocument>(2, new List<SearchGroupDocument>
                {
                    new SearchGroupDocument { Name = "Group 1" },
                    new SearchGroupDocument { Name = "Group 2" }
                }));

            var result = Assert.IsType<ViewResult>(await controller.Index(new GroupSearchViewModel()));
            Assert.Equal("GroupResults", result.ViewName);
            var model = Assert.IsType<GroupSearchViewModel>(result.Model);
            Assert.Equal(2, model.Count);
            Assert.Collection(model.Results,
                group => Assert.Equal("Group 1", group.Name),
                group => Assert.Equal("Group 2", group.Name));
        }

        [Fact]
        public async Task GroupSearch_Index_OneResultRedirectsToDetailPage()
        {
            groupReadService.Setup(x => x.SearchAsync(It.IsAny<GroupSearchPayload>(), principal))
                .ReturnsAsync(new ApiPagedResult<SearchGroupDocument>(1, new List<SearchGroupDocument>
                {
                    new SearchGroupDocument { Name = "Group 1", GroupUId = 123 }
                }));

            var result = Assert.IsType<RedirectToRouteResult>(await controller.Index(new GroupSearchViewModel()));
            Assert.Equal("GroupDetails", result.RouteName);
            Assert.Equal(123, result.RouteValues["id"]);
        }

        [Fact]
        public async Task GroupSearch_Index_SearchByIdRedirectsToDetailPage()
        {
            groupReadService.Setup(x => x.SearchByIdsAsync(It.IsAny<string>(), 1000, It.IsAny<string>(), It.IsAny<int?>(), principal))
                .ReturnsAsync(new ApiPagedResult<SearchGroupDocument>(1, new List<SearchGroupDocument>
                {
                    new SearchGroupDocument { Name = "Group 1000", GroupUId = 1000 }
                }));

            var model = new GroupSearchViewModel();
            model.GroupSearchModel.Text = "1000";
            var result = Assert.IsType<RedirectToRouteResult>(await controller.Index(model));
            Assert.Equal("GroupDetails", result.RouteName);
            Assert.Equal(1000, result.RouteValues["id"]);
        }

        [Fact]
        public async Task GroupSearch_Index_AutosuggestRedirectsToDetailPage()
        {
            var model = new GroupSearchViewModel();
            model.GroupSearchModel.AutoSuggestValue = "1000";
            var result = Assert.IsType<RedirectToRouteResult>(await controller.Index(model));
            Assert.Equal("GroupDetails", result.RouteName);
            Assert.Equal(1000, result.RouteValues["id"]);
            lookupService.VerifyNoOtherCalls();
        }
    }
}
