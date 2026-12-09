using Edubase.AcceptanceTests.GiasFrontEnd;
using Edubase.AcceptanceTests.Users;
using Xunit;

namespace Edubase.AcceptanceTests.Establishments
{

    [Binding]
    [Scope(Feature = "Establishments")]
    public sealed class EstablishmentsStepDefinitions
    {
        private readonly IUsers users;
        private readonly IGiasFrontEnd giasFrontEnd;
        private readonly IEstablishments establishments;
        private Establishment? establishment;
        private User? user;

        public EstablishmentsStepDefinitions(
            IUsers users,
            IGiasFrontEnd giasFrontEnd,
            IEstablishments establishments)
        {
            this.users = users;
            this.giasFrontEnd = giasFrontEnd;
            this.establishments = establishments;
        }

        [Given("a user is not signed in")]
        public void GivenAUserIsNotSignedIn()
        {
            // Each scenario receives a new, unauthenticated browser session.
        }

        [Given("a back office user is signed in")]
        public async Task GivenTheUserIsABackOfficeUser()
        {
            user = await users.GetBackOfficeUser();

            await giasFrontEnd.SignIn(user);
        }

        [When("the user requests the Establishment named {string}")]
        public async Task WhenTheUserRequestsTheEstablishmentNamed(string name)
        {
            establishment = await establishments.FindEstablishment(name);
        }

        [Then("the Establishment Name is {string}")]
        public void ThenTheEstablishmentNameIs(string name)
        {
            Assert.NotNull(establishment);
            Assert.Equal(name, establishment.Name);
        }

        [Then("the Establishment Type is {string}")]
        public void ThenTheEstablishmentTypeIs(string type)
        {
            Assert.NotNull(establishment);
            Assert.Equal(type, establishment.TypeName);
        }

        [Then("the Establishment is not found")]
        public void ThenTheEstablishmentIsNotFound()
        {
            Assert.Null(establishment);
        }

        [AfterScenario]
        public async Task ReleaseUser()
        {
            if (user != null)
            {
                await users.RemoveUser(user);
            }
        }
    }
}
