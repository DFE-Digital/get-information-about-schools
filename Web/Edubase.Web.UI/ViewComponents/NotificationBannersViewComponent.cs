using Edubase.Data.Repositories;
using Edubase.Web.UI.Models.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace Edubase.Web.UI.ViewComponents
{
    public class NotificationBannersViewComponent : ViewComponent
    {
        private readonly INotificationBannerRepository _bannerRepository;

        public NotificationBannersViewComponent(INotificationBannerRepository bannerRepository)
        {
            _bannerRepository = bannerRepository;
        }

        public IViewComponentResult Invoke()
        {
            return View("~/Views/Shared/_NotificationsBannersPartial.cshtml",
                new NotificationsBannersViewModel(_bannerRepository.GetNotificationBanners(2)));
        }
    }
}
