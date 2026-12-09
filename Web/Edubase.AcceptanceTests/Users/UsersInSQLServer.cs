using System.Collections.Concurrent;
using System.Globalization;
using Edubase.AcceptanceTests.Repositories;

namespace Edubase.AcceptanceTests.Users
{
    internal sealed class UsersInSqlServer : IUsers
    {
        private readonly AcceptanceTestsDbContext dbContext;
        private readonly IAcceptanceTestLogger logger;
        private static readonly ConcurrentDictionary<decimal, byte> usersInUse = new();

        internal UsersInSqlServer(AcceptanceTestsDbContext dbContext, IAcceptanceTestLogger logger)
        {
            this.dbContext = dbContext;
            this.logger = logger;
        }

        public Task<User> GetBackOfficeUser()
        {
            var backOfficeUsers =
                from user in dbContext.SystemUsers
                join userGroup in dbContext.UserGroups on user.UserGroupCode equals userGroup.code
                where userGroup.role == "ROLE_BACKOFFICE"
                select user;

            return GetAvailableUser(backOfficeUsers, "back-office", "GIAS Backoffice - TESTER ONLY");
        }

        public Task<User> GetIndependentSchoolsUser()
        {
            var independentSchoolsUsers = dbContext.SystemUsers.Where(user => user.UserGroupCode == "IEBT");

            return GetAvailableUser(independentSchoolsUsers, "IEBT", "GIAS Independent Schools - TESTER ONLY");
        }

        private async Task<User> GetAvailableUser(IQueryable<DboSystemUser> candidates, string description, string comment)
        {
            var availableUsers = candidates.Where(user => user.enabled == 1 && user.wsEnabled == 1);

            foreach (var systemUser in availableUsers)
            {
                if (usersInUse.TryAdd(systemUser.saUserId, 0))
                {
                    logger.LogInformation($"Reserved {description} user {systemUser.saUserId} for testing purposes.");

                    return await CreateUserFromSystemUser(systemUser, comment);
                }
            }

            throw new UserNotFoundException($"Could not find an unused {description} user in the database for testing purposes");
        }

        public async Task RemoveUser(User user)
        {
            var userId = decimal.Parse(
                user.AttributeStatementValue,
                CultureInfo.InvariantCulture);

            if (!usersInUse.TryRemove(userId, out _))
            {
                throw new InvalidOperationException($"User {userId} was not reserved.");
            }
        }

        private async Task<User> CreateUserFromSystemUser(DboSystemUser systemUser, string comment)
        {
            return new User
            {
                NameId = systemUser.username,
                AttributeStatementValue = systemUser.saUserId.ToString(),
                Comment = comment
            };
        }
    }
}
