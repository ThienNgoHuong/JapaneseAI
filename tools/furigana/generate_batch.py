import json
import os

import psycopg
import argparse

from furigana import generate_furigana


BATCH_SIZE = 500



def main():
    parser = argparse.ArgumentParser()

    parser.add_argument(
        "--refresh",
        action="store_true",
        help="Tạo lại Furigana cho các câu đã xử lý"
    )

    parser.add_argument(
        "--limit",
        type=int,
        default=None,
        help="Giới hạn số câu cần xử lý"
    )

    args = parser.parse_args()

    if args.limit is not None and args.limit <= 0:
        parser.error("--limit phải lớn hơn 0")

    connection_string = os.environ.get("JAPANESEAI_DB")

    if not connection_string:
        raise RuntimeError(
            "Chưa cấu hình biến môi trường JAPANESEAI_DB."
        )

    total = 0
    last_id = 0

    with psycopg.connect(connection_string) as conn:
        while True:
            if args.limit is not None:
                remaining = args.limit - total
                if remaining <= 0:
                    break
                batch_size = min(BATCH_SIZE, remaining)
            else:
                batch_size = BATCH_SIZE

            with conn.cursor() as cur:
                if args.refresh:
                    cur.execute(
                        '''
                        SELECT "Id", "JapaneseText"
                        FROM "ExampleSentences"
                        WHERE "Id" > %s
                        ORDER BY "Id"
                        LIMIT %s
                        ''',
                        (last_id, batch_size),
                    )
                else:
                    cur.execute(
                        '''
                        SELECT "Id", "JapaneseText"
                        FROM "ExampleSentences"
                        WHERE "Id" > %s
                          AND "FuriganaJson" IS NULL
                        ORDER BY "Id"
                        LIMIT %s
                        ''',
                        (last_id, batch_size),
                    )

                sentences = cur.fetchall()

                if not sentences:
                    break

                updates = []

                for sentence_id, japanese_text in sentences:
                    last_id = sentence_id

                    furigana = generate_furigana(japanese_text)

                    reconstructed = "".join(
                        part["text"] for part in furigana
                    )

                    if reconstructed != japanese_text:
                        print(
                            f"SKIP Id={sentence_id}: "
                            "Nội dung không khớp."
                        )
                        continue

                    updates.append(
                        (
                            json.dumps(
                                furigana,
                                ensure_ascii=False,
                            ),
                            sentence_id,
                        )
                    )

                if updates:
                    cur.executemany(
                        '''
                        UPDATE "ExampleSentences"
                        SET "FuriganaJson" = %s
                        WHERE "Id" = %s
                        ''',
                        updates,
                    )

            conn.commit()

            total += len(updates)
            print(f"Đã cập nhật: {total} câu")

    print("Hoàn tất!")



if __name__ == "__main__":
    main()