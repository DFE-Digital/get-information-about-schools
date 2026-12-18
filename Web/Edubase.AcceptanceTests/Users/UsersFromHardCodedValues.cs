namespace Edubase.AcceptanceTests.Users
{
    public class UsersFromHardCodedValues : IUsers
    {
        private readonly string environment;

        public UsersFromHardCodedValues(string environment)
        {
            this.environment = environment;
        }

        public async Task<User> GetBackOfficeUser()
        {
            if (environment == "test")
            {
                return new User
                {
                    UserName = "user_20170322155311_3600264",
                    SaUserId = "3600264",
                    Comment = "GIAS Backoffice - TESTER ONLY"
                };
            }

            return new User
            {
                UserName = "user_20170322155311_3600154",
                SaUserId = "3600154",
                Comment = "GIAS Backoffice - TESTER ONLY"
            };
        }

        public async Task<User> GetIEBTUser()
        {
            throw new UserNotFoundException("No hard-coded IEBT user is configured. Use the SQL Server user provider for IEBT scenarios.");
        }

        public async Task<User> GetAcademiesOperationsAndStrategyUser()
        {
            throw new UserNotFoundException("No hard-coded Academies Operations and Strategy user is configured. Use the SQL Server user provider for these scenarios.");
        }

        public async Task RemoveUser(User user)
        {
            // do nothing, as this is a hard coded user
        }
    }
}
