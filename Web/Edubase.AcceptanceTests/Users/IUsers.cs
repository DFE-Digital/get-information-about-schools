namespace Edubase.AcceptanceTests.Users
{
    public interface IUsers
    {
        Task<User> GetBackOfficeUser();
        Task<User> GetIEBTUser();
        Task<User> GetAcademiesOperationsAndStrategyUser();
        Task RemoveUser(User user);
    }
}
