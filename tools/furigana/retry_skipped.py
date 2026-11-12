
import os
import json
import psycopg

from furigana import generate_furigana


SKIPPED_IDS = [
    3246, 4207, 4278, 4305,
    4497, 4522, 4619, 4631,
    4649, 4767, 4885, 4908,
    5007, 5047, 5199, 5379,
]


def main():
    connection_string = os.environ.get("JAPANESEAI_DB")

    if not connection_string:
        raise RuntimeError("Thiếu biến môi trường JAPANESEAI_DB")

    updated = 0

    with psycopg.connect(connection_string) as conn:
        with conn.cursor() as cur:
            cur.execute(
                '''
                SELECT "Id", "JapaneseText"
                FROM "ExampleSentences"
                WHERE "Id" = ANY(%s)
                ORDER BY "Id"
                ''',
                (SKIPPED_IDS,),
            )

            sentences = cur.fetchall()

            for sentence_id, japanese_text in sentences:
                parts = generate_furigana(japanese_text)

                reconstructed = "".join(
                    part["text"] for part in parts
                )

                if reconstructed != japanese_text:
                    print(f"SKIP Id={sentence_id}: vẫn không khớp")
                    continue

                cur.execute(
                    '''
                    UPDATE "ExampleSentences"
                    SET "FuriganaJson" = %s
                    WHERE "Id" = %s
                    ''',
                    (
                        json.dumps(parts, ensure_ascii=False),
                        sentence_id,
                    ),
                )

                updated += 1
                print(f"OK Id={sentence_id}")

        conn.commit()

    print(f"Hoàn tất: {updated}/{len(SKIPPED_IDS)} câu")


if __name__ == "__main__":
    main()
