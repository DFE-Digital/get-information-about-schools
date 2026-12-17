using Edubase.Web.UI.Areas.Establishments.Models.Search;
using Edubase.Web.UI.Models.Search;
using Xunit;

namespace Edubase.Web.UIUnitTests.Areas.Establishments.Models
{
    public class EstablishmentSearchViewModelTests
    {
        [Fact]
        public void LocationCoordinateUsesValuesBoundAfterAnEarlyRead()
        {
            var model = new EstablishmentSearchViewModel();
            Assert.Null(model.LocationSearchCoordinate);

            model.LocationSearchModel.AutoSuggestValue = "51.539, -0.142";

            AssertCoordinate(model, 51.539, -0.142);
        }

        [Fact]
        public void LocationCoordinateUsesAReplacementSearchModel()
        {
            var model = new EstablishmentSearchViewModel();
            Assert.Null(model.LocationSearchCoordinate);

            model.LocationSearchModel = new SearchPayloadViewModel
            {
                Text = "Camden, London",
                AutoSuggestValue = "51.539, -0.142"
            };

            AssertCoordinate(model, 51.539, -0.142);
        }

        [Fact]
        public void LocationCoordinateTracksAChangedSelection()
        {
            var model = new EstablishmentSearchViewModel();
            model.LocationSearchModel.AutoSuggestValue = "51.539, -0.142";
            AssertCoordinate(model, 51.539, -0.142);

            model.LocationSearchModel.AutoSuggestValue = "52.47212600708008, -1.8777849674224854";

            AssertCoordinate(model, 52.47212600708008, -1.8777849674224854);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("undefined, undefined")]
        [InlineData("not a coordinate")]
        public void LocationCoordinateDoesNotRetainAPreviousValidSelection(string value)
        {
            var model = new EstablishmentSearchViewModel();
            model.LocationSearchModel.AutoSuggestValue = "51.539, -0.142";
            AssertCoordinate(model, 51.539, -0.142);

            model.LocationSearchModel.AutoSuggestValue = value;

            Assert.Null(model.LocationSearchCoordinate);
        }

        private static void AssertCoordinate(EstablishmentSearchViewModel model, double latitude, double longitude)
        {
            var coordinate = model.LocationSearchCoordinate;
            Assert.NotNull(coordinate);
            Assert.Equal(latitude, coordinate.Latitude);
            Assert.Equal(longitude, coordinate.Longitude);
        }
    }
}
