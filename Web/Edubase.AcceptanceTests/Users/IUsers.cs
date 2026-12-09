namespace Edubase.AcceptanceTests.Users
{
    public interface IUsers
    {
        Task<User> GetBackOfficeUser();
        Task<User> GetIndependentSchoolsUser();
        Task RemoveUser(User user);
    }
}
