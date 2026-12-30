using System.Buffers.Binary;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class StudyUnitOfWork : IStudyUnitOfWork
{
    private readonly JapaneseAIDbContext _context;
    public StudyUnitOfWork(JapaneseAIDbContext context)
    {
        _context = context;
    }

    public async Task<T> ExecuteAsync<T>(Guid owner, Func<Task<T>> operation, CancellationToken ct)
    {
        await using var tx = _context.Database.IsRelational() ? await _context.Database.BeginTransactionAsync(ct) : null;
        if (_context.Database.IsNpgsql())
        {
            var key = BinaryPrimitives.ReadInt64LittleEndian(owner.ToByteArray());
            await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})", ct);
        }

        _context.ChangeTracker.Clear();
        try
        {
            var result = await operation();
            await _context.SaveChangesAsync(ct);
            if (tx is not null)
                await tx.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateException)
        {
            _context.ChangeTracker.Clear();
            throw new StudyStorageConflictException();
        }
        catch
        {
            _context.ChangeTracker.Clear();
            throw;
        }
    }
}
