
export default function KanjiPage() {
    return (
        <main
            id="main-content"
            className="container dictionary-page"
            tabIndex={-1}
        >
            <section className="search-empty">
                <span
                    className="empty-symbol"
                    lang="ja"
                    aria-hidden="true"
                >
                    漢
                </span>

                <h2>Cùng khám phá Kanji</h2>

                <p>
                    Nhập Kanji hoặc âm Hán Việt vào thanh tìm kiếm
                    phía trên để xem gợi ý.
                </p>

                <p>
                    Nhấn Enter để mở Kanji đầu tiên,
                    hoặc chọn trực tiếp một Kanji trong danh sách.
                </p>
            </section>
        </main>
    )
}
