export default function HomePage() {
  return (
    <main className="flex min-h-screen flex-col items-center justify-center p-8">
      <div className="max-w-2xl text-center">
        <h1 className="text-4xl font-bold tracking-tight text-gray-900 sm:text-6xl">
          NexusAI Platform
        </h1>
        <p className="mt-6 text-lg leading-8 text-gray-600">
          AI-powered knowledge management and conversational AI.
          Upload documents, create knowledge bases, and chat with your data.
        </p>
        <div className="mt-10 flex items-center justify-center gap-x-6">
          <a
            href="/dashboard"
            className="rounded-md bg-indigo-600 px-3.5 py-2.5 text-sm font-semibold text-white shadow-sm hover:bg-indigo-500"
          >
            Get Started
          </a>
          <a href="/login" className="text-sm font-semibold text-gray-900">
            Log in →
          </a>
        </div>
      </div>
    </main>
  );
}
