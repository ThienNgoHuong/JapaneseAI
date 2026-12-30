using JapaneseAI.BLL.DTOs.Flashcards;
using JapaneseAI.BLL.Interfaces;
using System.Security.Cryptography;
using System.Text;
using JapaneseAI.DAL.Repositories.Interfaces;
using JapaneseAI.DAL.Entities;

namespace JapaneseAI.BLL.Services;
public sealed class FlashcardMissingException : Exception;
public sealed class FlashcardConflictException(string message) : Exception(message);
public sealed class FlashcardService : IFlashcardService
{
    private readonly IFlashcardRepository _repository;
    public FlashcardService(IFlashcardRepository repository)
    {
        _repository = repository;
    }

    private static FlashcardDeckDto Map(FlashcardDeck x, int count) => new(x.Id, x.Name, x.Description, count, x.UpdatedAt, x.Version);
    private static FlashcardDto Map(Flashcard x) =>
        new(x.Id, x.DeckId, x.Front, x.Back, x.Reading, x.Example, x.Notes, x.SourceKind, x.SourceId, x.SourceLabel, x.Version);
    public async Task<List<FlashcardDeckDto>> ListAsync(Guid owner, CancellationToken token) => (await _repository.ListAsync(owner, token)).Select(x => Map(x.Deck, x.Count)).ToList();
    public async Task<FlashcardDeckDto> SaveDeckAsync(Guid owner, Guid? id, FlashcardDeckInput input, CancellationToken token)
    {
        var name = Text(input.Name, 120, true, "Tên bộ thẻ");
        var description = Text(input.Description, 600, false, "Mô tả");
        var deck = id.HasValue ? await _repository.DeckAsync(owner, id.Value, true, token) ?? throw new FlashcardMissingException() : new FlashcardDeck
        {
            OwnerId = owner
        };
        if (id.HasValue && input.Version != deck.Version)
            throw Conflict();
        deck.Name = name;
        deck.Description = description;
        deck.UpdatedAt = DateTimeOffset.UtcNow;
        deck.Version = Guid.NewGuid();
        if (!id.HasValue)
            _repository.Add(deck);
        await SaveAsync(token);
        return Map(deck, await _repository.CountAsync(owner, deck.Id, token));
    }

    public async Task DeleteDeckAsync(Guid owner, Guid id, Guid version, CancellationToken token)
    {
        var deck = await _repository.DeckAsync(owner, id, true, token) ?? throw new FlashcardMissingException();
        if (deck.Version != version)
            throw Conflict();
        _repository.Remove(deck);
        await SaveAsync(token);
    }

    public async Task<FlashcardPage> PageAsync(Guid owner, Guid deckId, string? q, int offset, int limit, CancellationToken token)
    {
        var deck = await _repository.DeckAsync(owner, deckId, false, token) ?? throw new FlashcardMissingException();
        var count = await _repository.CountAsync(owner, deckId, token);
        q = Text(q, 100, false, "Từ khóa");
        offset = Math.Max(0, offset);
        limit = Math.Clamp(limit, 1, 50);
        var result = await _repository.PageAsync(owner, deckId, q, offset, limit, token);
        return new(Map(deck, count), result.Items.Select(Map).ToList(), result.Total, offset, (long)offset + result.Items.Count < result.Total);
    }

    public async Task<FlashcardDto> SaveCardAsync(Guid owner, Guid? id, FlashcardInput input, CancellationToken token)
    {
        var clean = Validate(input);
        var deck = await _repository.DeckAsync(owner, input.DeckId, true, token) ?? throw new FlashcardMissingException();
        var card = id.HasValue ? await _repository.CardAsync(owner, id.Value, token) ?? throw new FlashcardMissingException() : new Flashcard();
        if (id.HasValue && input.Version != card.Version)
            throw Conflict();
        var fingerprint = Fingerprint(clean);
        if (await _repository.DuplicateAsync(owner, input.DeckId, fingerprint, card.Id, token))
            throw new FlashcardConflictException("Thẻ này đã có trong bộ thẻ. Bạn có thể chọn bộ khác hoặc sửa thẻ hiện có.");
        card.DeckId = deck.Id;
        card.Front = clean.Front;
        card.Back = clean.Back;
        card.Reading = clean.Reading ?? "";
        card.Example = clean.Example ?? "";
        card.Notes = clean.Notes ?? "";
        card.SourceKind = clean.SourceKind;
        card.SourceId = clean.SourceId;
        card.SourceLabel = clean.SourceLabel ?? "";
        card.Fingerprint = fingerprint;
        card.Version = Guid.NewGuid();
        card.UpdatedAt = DateTimeOffset.UtcNow;
        if (!id.HasValue)
            _repository.Add(card);
        deck.UpdatedAt = DateTimeOffset.UtcNow;
        deck.Version = Guid.NewGuid();
        await SaveAsync(token);
        return Map(card);
    }

    public async Task DeleteCardAsync(Guid owner, Guid id, Guid version, CancellationToken token)
    {
        var card = await _repository.CardAsync(owner, id, token) ?? throw new FlashcardMissingException();
        if (card.Version != version)
            throw Conflict();
        _repository.Remove(card);
        await SaveAsync(token);
    }

    public static FlashcardInput Validate(FlashcardInput x)
    {
        if (x.DeckId == Guid.Empty)
            throw new ArgumentException("Hãy chọn bộ thẻ.");
        var kind = x.SourceKind ?? "manual";
        var id = x.SourceId;
        if (kind is not ("manual" or "vocabulary" or "kanji" or "grammar" or "reading"))
            throw new ArgumentException("Nguồn thẻ không hợp lệ.");
        if (kind == "manual")
            id = null;
        else if (kind == "kanji")
        {
            var runes = (id ?? "").EnumerateRunes().ToArray();
            if (runes.Length != 1 || !((runes[0].Value >= 0x3400 && runes[0].Value <= 0x9fff) || (runes[0].Value >= 0xf900 && runes[0].Value <= 0xfaff) || (runes[0].Value >= 0x20000 && runes[0].Value <= 0x323af) || runes[0].Value == 0x3007))
                throw new ArgumentException("Nguồn Kanji không hợp lệ.");
        }
        else
        {
            if (!int.TryParse(id, out var number) || number < 1)
                throw new ArgumentException("Nguồn thẻ không hợp lệ.");
            id = number.ToString();
        }

        return x with
        {
            Front = Text(x.Front, 500, true, "Mặt trước"),
            Back = Text(x.Back, 8000, true, "Mặt sau"),
            Reading = Text(x.Reading, 500, false, "Cách đọc"),
            Example = Text(x.Example, 4000, false, "Ngữ cảnh"),
            Notes = Text(x.Notes, 4000, false, "Ghi chú"),
            SourceKind = kind,
            SourceId = id,
            SourceLabel = Text(x.SourceLabel, 200, false, "Tên nguồn")
        };
    }

    public static string Fingerprint(FlashcardInput x)
    {
        var text = x.SourceKind is "vocabulary" or "kanji" ? $"{x.SourceKind}\0{x.SourceId}" : $"{x.SourceKind}\0{x.SourceId}\0{x.Front}\0{(x.SourceKind == "manual" ? x.Back : "")}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    private static string Text(string? value, int max, bool required, string field)
    {
        value = (value ?? "").Trim().Normalize(NormalizationForm.FormC);
        if ((required && value.Length == 0) || value.Length > max)
            throw new ArgumentException($"{field}: {(required ? "không được để trống, " : "")}tối đa {max} ký tự.");
        if (value.Contains('\0'))
            throw new ArgumentException($"{field} có ký tự không hợp lệ.");
        return value;
    }

    private static FlashcardConflictException Conflict() => new("Nội dung đã thay đổi ở cửa sổ khác. Hãy tải lại trước khi lưu.");
    private async Task SaveAsync(CancellationToken token)
    {
        try
        {
            await _repository.SaveAsync(token);
        }
        catch (DataConflictException e)
        {
            throw new FlashcardConflictException(e.Message);
        }
    }
}
