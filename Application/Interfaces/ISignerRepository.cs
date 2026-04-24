using DigiSign.Domain.Entities;

namespace DigiSign.Application.Interfaces;

public interface ISignerRepository
{
    Task<IEnumerable<Signer>> GetAllAsync();
    Task<Signer?> GetByIdAsync(int id);
    Task<Signer> AddAsync(Signer signer);
    Task UpdateAsync(Signer signer);
    Task SoftDeleteAsync(int id);
}
