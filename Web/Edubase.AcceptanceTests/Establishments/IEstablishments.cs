namespace Edubase.AcceptanceTests.Establishments
{
    public interface IEstablishments
    {
        Task<Establishment?> FindEstablishment(string name);
    }
}
