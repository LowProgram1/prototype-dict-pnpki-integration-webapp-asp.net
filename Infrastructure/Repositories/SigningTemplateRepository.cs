using DigiSign.Application.Interfaces;
using DigiSign.Domain.Entities;
using DigiSign.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DigiSign.Infrastructure.Repositories;

public class SigningTemplateRepository(AppDbContext context) : ISigningTemplateRepository
{
    public async Task<IEnumerable<SigningTemplate>> GetAllAsync() =>
        await context.SigningTemplates
                     .Include(t => t.Signer)
                     .Where(t => t.IsActive)
                     .OrderByDescending(t => t.CreatedAt)
                     .ToListAsync();

    public async Task<SigningTemplate?> GetByIdAsync(int id) =>
        await context.SigningTemplates
                     .Include(t => t.Signer)
                     .FirstOrDefaultAsync(t => t.Id == id);

    public async Task<SigningTemplate> AddAsync(SigningTemplate template)
    {
        context.SigningTemplates.Add(template);
        await context.SaveChangesAsync();
        return template;
    }

    public async Task UpdateAsync(SigningTemplate template)
    {
        context.SigningTemplates.Update(template);
        await context.SaveChangesAsync();
    }

    public async Task SoftDeleteAsync(int id)
    {
        var template = await GetByIdAsync(id);
        if (template is null) return;

        template.IsActive = false;
        await context.SaveChangesAsync();
    }
}
