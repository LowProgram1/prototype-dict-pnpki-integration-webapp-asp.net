using DigiSign.Domain.Entities;

namespace DigiSign.Application.Interfaces;

public interface ISigningTemplateRepository
{
    Task<IEnumerable<SigningTemplate>> GetAllAsync();
    Task<SigningTemplate?> GetByIdAsync(int id);
    Task<SigningTemplate> AddAsync(SigningTemplate template);
    Task UpdateAsync(SigningTemplate template);
    Task SoftDeleteAsync(int id);
}
