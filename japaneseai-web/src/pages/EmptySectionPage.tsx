export default function EmptySectionPage({ title }: { title: string }) {
  return <main id="main-content" className="container empty-section-page" tabIndex={-1}>
    <h1>{title}</h1>
  </main>
}
