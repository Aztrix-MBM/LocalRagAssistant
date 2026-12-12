# PROJECT: Local-First Document RAG Assistant

> **Instruction for AI agent (Antigravity):** Read this whole file before writing any code. Build in the milestone order in Section 9. Build only the milestone the user names. Do not add features outside the MVP scope (Section 4). Keep code comments in English. Keep all model names and URLs in `appsettings.json`, never hard-coded.

---

## 1. Overview

A fully offline AI assistant. The user uploads PDF, Markdown, or TXT files and asks questions about them. Answers come only from the uploaded content, and each answer names its source file and page. All processing runs on the user's own machine. No document data leaves the machine.

**One-line goal:** Ask questions to your own documents, privately, with citations.

---

## 2. Problem

- Ctrl+F only matches keywords, not meaning, so searching notes and research papers is slow.
- Uploading private documents to cloud AI tools is a privacy risk.
- Users need quick answers with proof of where they came from.

---

## 3. Target Users

| User | Use case |
|---|---|
| Students | Lecture notes and exam prep |
| Researchers | Finding points across multiple papers |
| Professionals | Searching contracts, manuals, and reports |

---

## 4. Scope

### MVP (must build)
1. Upload PDF, Markdown, and TXT files
2. Extract text per page (PdfPig for PDF)
3. Split text into chunks (about 400 words, 50-word overlap)
4. Generate embeddings with the local Ollama embedding model
5. Store chunks and embeddings in SQLite
6. Semantic search using cosine similarity (top 5 chunks)
7. Generate an answer with the local Ollama chat model
8. Show the answer with source file name and page number
9. If the answer is not in the documents, reply that it is not found
10. Persistent chat history (v2)

### Out of scope for MVP (do NOT build yet)
- User login or accounts
- Cloud deployment
- OCR for scanned PDFs
- DOCX, image, or audio support
- Multiple workspaces
- Integration with other projects

---

## 5. Tech Stack

| Layer | Choice |
|---|---|
| Language and framework | C#, ASP.NET Core (.NET 8 or 9) |
| PDF parsing | PdfPig (NuGet: `PdfPig`) |
| AI abstraction | Microsoft.Extensions.AI |
| Embedding model | Ollama `nomic-embed-text` |
| Chat model | Ollama `llama3.1:8b` |
| Ollama server | `http://localhost:11434` |
| Ollama client | OllamaSharp (optional; plain HttpClient is fine) |
| Database | SQLite via Microsoft.Data.Sqlite or EF Core |
| Vector search | Brute-force cosine similarity in C#. Upgrade to sqlite-vec only if needed |
| Frontend | Simple HTML + vanilla JS page served by ASP.NET Core (or Blazor if preferred) |

**Model config (`appsettings.json`):**
```json
{
  "Ollama": {
    "BaseUrl": "http://localhost:11434",
    "EmbeddingModel": "nomic-embed-text",
    "ChatModel": "llama3.1:8b"
  }
}
```

**Future option:** For better Tamil answers, switch `ChatModel` to `qwen2.5:14b` (about 9 GB, run `ollama pull qwen2.5:14b`). Change only the config value, not the code.

---

## 6. Architecture

```
Web UI (upload + chat)
        |
        v
ASP.NET Core API
  - POST /api/documents    (upload and ingest)
  - POST /api/ask          (question and answer)
  - GET  /api/documents    (list uploaded files)
        |
        +--> IngestionService  -> PdfPig -> Chunker -> Ollama (embed) -> SQLite
        |
        +--> QueryService     -> Ollama (embed question) -> cosine search -> Ollama (chat) -> answer
```

---

## 7. Data Model

```sql
CREATE TABLE Documents (
    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
    FileName    TEXT NOT NULL,
    ContentHash TEXT NOT NULL UNIQUE,   -- used to skip duplicate uploads
    UploadedAt  TEXT NOT NULL,
    PageCount   INTEGER NOT NULL
);

CREATE TABLE Chunks (
    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
    DocumentId  INTEGER NOT NULL REFERENCES Documents(Id) ON DELETE CASCADE,
    PageNumber  INTEGER NOT NULL,
    ChunkIndex  INTEGER NOT NULL,
    Text        TEXT NOT NULL,
    Embedding   BLOB NOT NULL       -- float[] stored as little-endian bytes
);
```

---

## 8. Key Rules and Behaviour

- **Chunking:** About 400 words per chunk, 50-word overlap. Avoid splitting inside a sentence.
- **Embedding:** Embed each chunk once, at ingestion time. Never re-embed on every query.
- **Retrieval:** Return the top 5 chunks by cosine similarity. Ignore chunks below a similarity threshold (start at 0.3 and tune).
- **Prompt template** (use this structure exactly):
  ```
  System: Answer only from the context below. If the answer is not in the context,
  reply: "Ithu documents-la illai." Always mention the source file and page.

  Context:
  [Source: {FileName}, page {PageNumber}]
  {ChunkText}
  ...

  Question: {UserQuestion}
  ```
- **Answer language:** Reply in the same language as the user's question. Tamil and English are both allowed.
- **Errors:** If Ollama is not running, return a clear message: "Ollama-ah start pannunga." Do not crash.
- **Scanned PDFs:** If a page has no extractable text, log a warning and skip it. Do not fail the whole upload.
- **Duplicates:** If a file with the same hash is uploaded again, skip ingestion and tell the user it already exists.

---

## 9. Build Milestones (follow in order)

### Milestone 1: Ingestion (console app first)
- Read a PDF with PdfPig, page by page.
- Implement the chunker (Section 8 rules).
- Print chunks with page numbers to the console.
- **Done when:** A 10-page PDF produces sensible chunks.

### Milestone 2: Embeddings and storage
- Call the Ollama embedding endpoint: `POST {BaseUrl}/api/embeddings` with the `EmbeddingModel`.
- Save documents and chunks with vectors into SQLite using Section 7.
- **Done when:** Re-running ingestion on the same file does not create duplicates.

### Milestone 3: Search and answer
- Embed the user question with the same embedding model.
- Load chunk vectors, compute cosine similarity, take the top 5.
- Build the prompt from Section 8 and call `POST {BaseUrl}/api/chat` with the `ChatModel`.
- **Done when:** A CLI answers 3 test questions correctly, with sources.

### Milestone 4: Web API and UI
- Add `POST /api/documents`, `POST /api/ask`, `GET /api/documents`.
- Build a single-page UI: file upload, document list, chat box, answer with a source list.
- **Done when:** The full flow works in the browser.

### Milestone 5: Polish
- Error handling (Section 8).
- README with setup steps: .NET install, Ollama install, model pulls.
- Unit tests for the chunker and cosine similarity.

### Milestone 6: Persistent Chat History (v2)
- Save each question, answer, sources JSON, chat-model flag, and timestamp in SQLite (`ChatMessages`).
- Add `GET /api/chat/history` (last N messages, newest first) and `DELETE /api/chat/history` (clear history).
- Display persistent chat history below the question box in the UI with a Clear history button and confirmation dialog.
- **Done when:** Reloading the browser page still shows previous Q&A entries with sources.

---

## 10. Coding Standards

- Use dependency injection for all services.
- Folders: services in `Services/`, data access in `Data/`, endpoints in `Endpoints/`.
- Use async for all I/O (file reads, HTTP, database).
- No hard-coded paths or model names. Put them in `appsettings.json`.
- Add a short XML doc comment on public methods.

---

## 11. Acceptance Criteria (final check)

- [ ] Uploads a 20-page PDF without crashing
- [ ] Answers 3 known questions correctly from that PDF
- [ ] Shows at least one correct source for every answer
- [ ] Replies "Ithu documents-la illai." to an off-topic question
- [ ] Works with Wi-Fi turned off, after the models are downloaded
- [ ] README lets a new user run the project in under 15 minutes

---

## 12. Future Scope (not for now)

- Multiple document collections per subject or project
- Chat history
- DOCX and image OCR
- Export answers as notes
- Merge with AI Student OS as the document memory layer

---

## 13. Setup for the Human (user)

**Already installed on this machine:**
- Ollama
- `llama3.1:8b` (chat model)
- `nomic-embed-text` (embedding model)

**Still needed:**
1. .NET 8 or 9 SDK
2. An IDE or Antigravity workspace with this file open

**How to work with the agent:**
- Start with Milestone 1 only. Ask the agent: "Read PROJECT.md and build only Milestone 1."
- Test each milestone before moving to the next.

**Check models anytime:** `ollama list`
