"""Original kana teaching metadata. Audio mapping is explicit and auditable."""
ROWS = [
    ('vowels','あいうえお',['a','i','u','e','o']),
    ('k','かきくけこ',['ka','ki','ku','ke','ko']),
    ('s','さしすせそ',['sa','shi','su','se','so']),
    ('t','たちつてと',['ta','chi','tsu','te','to']),
    ('n','なにぬねの',['na','ni','nu','ne','no']),
    ('h','はひふへほ',['ha','hi','fu','he','ho']),
    ('m','まみむめも',['ma','mi','mu','me','mo']),
    ('y','や ゆ よ',['ya',None,'yu',None,'yo']),
    ('r','らりるれろ',['ra','ri','ru','re','ro']),
    ('w','わ   を',['wa',None,None,None,'wo']),
    ('nasal','ん    ',['n',None,None,None,None]),
    ('g','がぎぐげご',['ga','gi','gu','ge','go']),
    ('z','ざじずぜぞ',['za','ji','zu','ze','zo']),
    ('d','だぢづでど',['da','di','du','de','do']),
    ('b','ばびぶべぼ',['ba','bi','bu','be','bo']),
    ('p','ぱぴぷぺぽ',['pa','pi','pu','pe','po']),
]
ROMAJI = {'di':'ji','du':'zu','wo':'o (wo)'}
FILES = {'a':'Ja-A.oga','e':'Ja-E.oga','i':'Japanese I.ogg','u':'Japanese U.ogg','o':'Japanese O.ogg',
         'n':'Japanese N.ogg','ka':'Ja-Ka.oga','so':'Ja-So.oga','chi':'Japanese ti.ogg','fu':'Japanese hu.ogg','ji':'Japanese zi.ogg'}
NOTES = {
    'ha':'は đọc ha khi là chữ trong từ; khi làm trợ từ chủ đề thường đọc wa.',
    'he':'へ đọc he khi là chữ trong từ; khi làm trợ từ chỉ hướng thường đọc e.',
    'wo':'を / ヲ: cách viết romaji thường là wo; trong tiếng Nhật chuẩn hiện đại thường đọc o.',
    'di':'ぢ / ヂ thường phát âm giống じ / ジ trong tiếng Nhật chuẩn; cách gõ thường dùng di.',
    'du':'づ / ヅ thường phát âm giống ず / ズ trong tiếng Nhật chuẩn; cách gõ thường dùng du.',
    'n':'ん / ン là một mora; cách phát âm thay đổi theo âm đứng sau.',
    'shi':'し / シ đọc shi, không đọc như si trong tiếng Việt.',
    'chi':'ち / チ đọc chi; cách gõ có thể dùng chi hoặc ti.',
    'tsu':'つ / ツ đọc tsu. Chữ nhỏ っ / ッ có chức năng khác, không đọc như つ đứng riêng.',
}


def catalog():
    sounds, characters = [], []
    for row_order,(row,chars,keys) in enumerate(ROWS):
        group = 'basic' if row_order < 11 else 'semivoiced' if row == 'p' else 'voiced'
        for column,(symbol,key) in enumerate(zip(chars,keys)):
            if not key: continue
            sounds.append(dict(key=key, hira=symbol, title='File:'+FILES.get(key,'Japanese '+key+'.ogg')))
            for script,display in [('hiragana',symbol),('katakana',chr(ord(symbol)+0x60))]:
                characters.append(dict(script=script,symbol=display,soundKey=key,romaji=ROMAJI.get(key,key),
                    group=group,row=row,rowOrder=row_order,column=column,sortOrder=row_order*5+column,
                    note=NOTES.get(key,'')))
    return sounds,characters
