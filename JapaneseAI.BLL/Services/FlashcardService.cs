using System.Security.Cryptography;
using System.Text;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
namespace JapaneseAI.BLL.Services;

public sealed record FlashcardDeckInput(string Name,string? Description,Guid? Version=null);
public sealed record FlashcardInput(Guid DeckId,string Front,string Back,string? Reading=null,string? Example=null,string? Notes=null,
    string SourceKind="manual",string? SourceId=null,string? SourceLabel=null,Guid? Version=null);
public sealed record FlashcardDeckDto(Guid Id,string Name,string Description,int CardCount,DateTimeOffset UpdatedAt,Guid Version);
public sealed record FlashcardDto(Guid Id,Guid DeckId,string Front,string Back,string Reading,string Example,string Notes,string SourceKind,string? SourceId,string SourceLabel,Guid Version);
public sealed record FlashcardPage(FlashcardDeckDto Deck,List<FlashcardDto> Items,int Total,int Offset,bool HasMore);
public sealed class FlashcardMissingException : Exception;
public sealed class FlashcardConflictException(string message) : Exception(message);

public sealed class FlashcardService(FlashcardsDbContext db)
{
    private IQueryable<FlashcardDeck> Decks(Guid owner)=>db.FlashcardDecks.Where(x=>x.OwnerId==owner);
    private IQueryable<Flashcard> Cards(Guid owner)=>db.Flashcards.Where(x=>x.Deck.OwnerId==owner);
    private static FlashcardDeckDto Map(FlashcardDeck x,int count)=>new(x.Id,x.Name,x.Description,count,x.UpdatedAt,x.Version);
    private static FlashcardDto Map(Flashcard x)=>new(x.Id,x.DeckId,x.Front,x.Back,x.Reading,x.Example,x.Notes,x.SourceKind,x.SourceId,x.SourceLabel,x.Version);
    public Task<List<FlashcardDeckDto>> ListAsync(Guid owner,CancellationToken token)=>Decks(owner).AsNoTracking()
        .OrderByDescending(x=>x.UpdatedAt).ThenBy(x=>x.Id).Select(x=>new FlashcardDeckDto(x.Id,x.Name,x.Description,x.Cards.Count,x.UpdatedAt,x.Version)).ToListAsync(token);
    public async Task<FlashcardDeckDto> SaveDeckAsync(Guid owner,Guid? id,FlashcardDeckInput input,CancellationToken token)
    {
        var name=Text(input.Name,120,true,"Tên bộ thẻ");var description=Text(input.Description,600,false,"Mô tả");
        var deck=id.HasValue?await Decks(owner).SingleOrDefaultAsync(x=>x.Id==id,token)??throw new FlashcardMissingException():new FlashcardDeck{OwnerId=owner};
        if(id.HasValue&&input.Version!=deck.Version)throw Conflict();
        deck.Name=name;deck.Description=description;deck.UpdatedAt=DateTimeOffset.UtcNow;deck.Version=Guid.NewGuid();
        if(!id.HasValue)db.FlashcardDecks.Add(deck);
        await SaveAsync(token);return Map(deck,await db.Flashcards.CountAsync(x=>x.DeckId==deck.Id,token));
    }
    public async Task DeleteDeckAsync(Guid owner,Guid id,Guid version,CancellationToken token)
    {
        var deck=await Decks(owner).SingleOrDefaultAsync(x=>x.Id==id,token)??throw new FlashcardMissingException();
        if(deck.Version!=version)throw Conflict();db.Remove(deck);await SaveAsync(token);
    }
    public async Task<FlashcardPage> PageAsync(Guid owner,Guid deckId,string? q,int offset,int limit,CancellationToken token)
    {
        var deck=await Decks(owner).AsNoTracking().SingleOrDefaultAsync(x=>x.Id==deckId,token)??throw new FlashcardMissingException();
        var rows=Cards(owner).AsNoTracking().Where(x=>x.DeckId==deckId);var count=await rows.CountAsync(token);
        q=Text(q,100,false,"Từ khóa");
        if(q.Length>0){var pattern="%"+q.Replace("\\","\\\\").Replace("%","\\%").Replace("_","\\_")+"%";
            rows=rows.Where(x=>EF.Functions.ILike(x.Front,pattern,"\\")||EF.Functions.ILike(x.Back,pattern,"\\")||EF.Functions.ILike(x.Reading,pattern,"\\"));}
        var total=await rows.CountAsync(token);offset=Math.Max(0,offset);limit=Math.Clamp(limit,1,50);
        var items=await rows.OrderBy(x=>x.CreatedAt).ThenBy(x=>x.Id).Skip(offset).Take(limit).ToListAsync(token);
        return new(Map(deck,count),items.Select(Map).ToList(),total,offset,(long)offset+items.Count<total);
    }
    public async Task<FlashcardDto> SaveCardAsync(Guid owner,Guid? id,FlashcardInput input,CancellationToken token)
    {
        var clean=Validate(input);
        var deck=await Decks(owner).SingleOrDefaultAsync(x=>x.Id==input.DeckId,token)??throw new FlashcardMissingException();
        var card=id.HasValue?await Cards(owner).SingleOrDefaultAsync(x=>x.Id==id,token)??throw new FlashcardMissingException():new Flashcard();
        if(id.HasValue&&input.Version!=card.Version)throw Conflict();
        var fingerprint=Fingerprint(clean);
        if(await db.Flashcards.AnyAsync(x=>x.DeckId==input.DeckId&&x.Fingerprint==fingerprint&&x.Id!=card.Id,token))
            throw new FlashcardConflictException("Thẻ này đã có trong bộ thẻ. Bạn có thể chọn bộ khác hoặc sửa thẻ hiện có.");
        card.DeckId=deck.Id;card.Front=clean.Front;card.Back=clean.Back;card.Reading=clean.Reading??"";
        card.Example=clean.Example??"";card.Notes=clean.Notes??"";card.SourceKind=clean.SourceKind;card.SourceId=clean.SourceId;
        card.SourceLabel=clean.SourceLabel??"";card.Fingerprint=fingerprint;card.Version=Guid.NewGuid();card.UpdatedAt=DateTimeOffset.UtcNow;
        if(!id.HasValue)db.Flashcards.Add(card);
        deck.UpdatedAt=DateTimeOffset.UtcNow;deck.Version=Guid.NewGuid();
        await SaveAsync(token);return Map(card);
    }
    public async Task DeleteCardAsync(Guid owner,Guid id,Guid version,CancellationToken token)
    {
        var card=await Cards(owner).SingleOrDefaultAsync(x=>x.Id==id,token)??throw new FlashcardMissingException();
        if(card.Version!=version)throw Conflict();db.Remove(card);await SaveAsync(token);
    }
    public static FlashcardInput Validate(FlashcardInput x)
    {
        if(x.DeckId==Guid.Empty)throw new ArgumentException("Hãy chọn bộ thẻ.");
        var kind=x.SourceKind??"manual";var id=x.SourceId;
        if(kind is not ("manual" or "vocabulary" or "kanji" or "grammar" or "reading"))throw new ArgumentException("Nguồn thẻ không hợp lệ.");
        if(kind=="manual")id=null;
        else if(kind=="kanji"){
            var runes=(id??"").EnumerateRunes().ToArray();
            if(runes.Length!=1||!((runes[0].Value>=0x3400&&runes[0].Value<=0x9fff)||(runes[0].Value>=0xf900&&runes[0].Value<=0xfaff)||(runes[0].Value>=0x20000&&runes[0].Value<=0x323af)||runes[0].Value==0x3007))throw new ArgumentException("Nguồn Kanji không hợp lệ.");
        }else {if(!int.TryParse(id,out var number)||number<1)throw new ArgumentException("Nguồn thẻ không hợp lệ.");id=number.ToString();}
        return x with{Front=Text(x.Front,500,true,"Mặt trước"),Back=Text(x.Back,8000,true,"Mặt sau"),Reading=Text(x.Reading,500,false,"Cách đọc"),
            Example=Text(x.Example,4000,false,"Ngữ cảnh"),Notes=Text(x.Notes,4000,false,"Ghi chú"),SourceKind=kind,SourceId=id,SourceLabel=Text(x.SourceLabel,200,false,"Tên nguồn")};
    }
    public static string Fingerprint(FlashcardInput x)
    {
        var text=x.SourceKind is "vocabulary" or "kanji"?$"{x.SourceKind}\0{x.SourceId}":$"{x.SourceKind}\0{x.SourceId}\0{x.Front}\0{(x.SourceKind=="manual"?x.Back:"")}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
    private static string Text(string? value,int max,bool required,string field)
    {
        value=(value??"").Trim().Normalize(NormalizationForm.FormC);
        if((required&&value.Length==0)||value.Length>max)throw new ArgumentException($"{field}: {(required?"không được để trống, ":"")}tối đa {max} ký tự.");
        if(value.Contains('\0'))throw new ArgumentException($"{field} có ký tự không hợp lệ.");return value;
    }
    private static FlashcardConflictException Conflict()=>new("Nội dung đã thay đổi ở cửa sổ khác. Hãy tải lại trước khi lưu.");
    private async Task SaveAsync(CancellationToken token)
    {
        try{await db.SaveChangesAsync(token);}
        catch(DbUpdateConcurrencyException){throw Conflict();}
        catch(DbUpdateException e)when(e.InnerException is PostgresException{SqlState:"23505"}){throw new FlashcardConflictException("Thẻ này đã có trong bộ thẻ.");}
    }
}
