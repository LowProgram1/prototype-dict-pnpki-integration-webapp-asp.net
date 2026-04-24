using DigiSign.Application.Interfaces;
using DigiSign.Domain.Entities;
using DigiSign.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DigiSign.Infrastructure.Repositories;

public class SignerRepository(AppDbContext context) : ISignerRepository
{
    public async Task<IEnumerable<Signer>> GetAllAsync() =>
        await context.Signers
                     .Where(s => s.IsActive)
                     .OrderByDescending(s => s.CreatedAt)
                     .ToListAsync();

    public async Task<Signer?> GetByIdAsync(int id) =>
        await context.Signers.FirstOrDefaultAsync(s => s.Id == id);

    public async Task<Signer> AddAsync(Signer signer)
    {
        context.Signers.Add(signer);
        await context.SaveChangesAsync();
        return signer;
    }

    public async Task UpdateAsync(Signer signer)
    {
        context.Signers.Update(signer);
        await context.SaveChangesAsync();
    }

    public async Task SoftDeleteAsync(int id)
    {
        var signer = await GetByIdAsync(id);
        if (signer is null) return;

        signer.IsActive = false;
        await context.SaveChangesAsync();
    }
}
