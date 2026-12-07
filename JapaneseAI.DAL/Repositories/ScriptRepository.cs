using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
namespace JapaneseAI.DAL.Repositories;
public sealed class ScriptRepository(JapaneseAIDbContext db):IScriptRepository
{
    public Task<List<KanaCharacter>> KanaAsync(string script,CancellationToken token)=>db.KanaCharacters.AsNoTracking()
        .Where(c=>c.Script==script).OrderBy(c=>c.SortOrder).Include(c=>c.Audio).ToListAsync(token);
    public Task<ScriptAudio?> AudioAsync(int id,CancellationToken token)=>db.ScriptAudios.AsNoTracking().SingleOrDefaultAsync(a=>a.Id==id,token);
}
