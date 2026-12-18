using Edubase.AcceptanceTests.GiasFrontEnd.Pages;
using Edubase.AcceptanceTests.Users;

namespace Edubase.AcceptanceTests.GiasFrontEnd
{
    internal interface IGiasFrontEnd : IAsyncDisposable
    {
        Task<GiasHomePage> OpenHomePage();
        Task<GiasEstablishmentSearchPage> OpenEstablishmentSearchPage();
        Task SignIn(User user);
        Task SignOut();
    }
}
