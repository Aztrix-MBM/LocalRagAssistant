<p align="center">
  <img src="wwwroot/logo.jpg" alt="LocalRagAssistant Logo" width="160" />
</p>

# Local-First Document RAG Assistant

A private, offline document Q&A assistant that runs completely on your own Windows computer. Upload your lecture notes, contracts, manuals, slides, or reports and ask questions in plain English or Tamil—every answer is grounded in your files with exact source citations, and your documents never leave your machine (*ungal documents machine-ah vittu veliya pogathu*).

[Demo video - add link]

---

## Features

- **Multi-format support:** Upload `.pdf`, `.txt`, `.md`, `.pptx` (PowerPoint), and `.docx` (Word) files (up to 20 MB each).
- **Grounded answers with citations:** Every reply names the exact source file and page/slide/section number.
- **No hallucinated guesses:** Replies `"Ithu documents-la illai."` when an answer is not present in your uploaded files.
- **Persistent chat history:** Keeps your recent Q&A sessions locally in SQLite with one-click **Clear history**.
- **Document management:** Skip duplicate uploads automatically via SHA-256 hash and delete any document (with cascaded chunk cleanup) from the UI.
- **English & Tamil support:** Ask questions in English or Tamil (*Tamil-um English-um rendu language-lum kekkalam*).

---

## Requirements

- **OS:** Windows 10 or Windows 11 (64-bit)
- **RAM:** 8 GB minimum (16 GB recommended)
- **Disk space:** About 6 GB free space for local AI models
- **Ollama:** Installed locally ([ollama.com/download](https://ollama.com/download))

---

## Quick Start (End Users — No Coding Needed)

1. Download **`LocalRagAssistant-win-x64.zip`** from the GitHub Release and extract it to a folder.
2. Install **[Ollama](https://ollama.com/download)** and make sure it is running.
3. Open a terminal and pull the two local AI models once:
   ```bash
   ollama pull nomic-embed-text
   ollama pull llama3.1:8b
   ```
4. Double-click **`LocalRagAssistant.exe`** inside the extracted folder.
5. Open your browser and go to **`http://localhost:5000`**.

---

## Privacy

- All PDF/Office parsing, chunking, vector storage (`Data/rag.db`), and similarity search run **100% locally** on your machine.
- All AI inference (embeddings and chat) runs locally through Ollama on `localhost` (`http://localhost:11434`).
- The application makes **no external network calls**—verified by inspecting all `HttpClient` registrations in `Program.cs` (`IEmbeddingService` and `IChatService`), both of which set `BaseAddress` exclusively from `Ollama:BaseUrl` in `appsettings.json`.
- After the two models are pulled once, everything works offline even with Wi-Fi turned off.

---

## Developer Setup

### 1. Prerequisites (5 mins)

1. **[.NET 8 or 9 SDK](https://dotnet.microsoft.com/download)**  
   Verify: `dotnet --version`
2. **[Ollama](https://ollama.com/download)**  
   Verify: `ollama --version`

### 2. Pull Local AI Models (5–8 mins)

Make sure Ollama is running (`ollama serve`), then pull both models once:

```bash
ollama pull nomic-embed-text
ollama pull llama3.1:8b
```

Verify both models are ready:

```bash
ollama list
```

*(Optional: for better Tamil answers, pull `qwen2.5:14b` and update `"ChatModel"` in `appsettings.json`.)*

### 3. Run the App (1 min)

#### Web UI + API (recommended)
```bash
dotnet run
```
Open your browser and go to: **`http://localhost:5000`**

- Upload a `.pdf`, `.txt`, `.md`, `.pptx`, or `.docx` file (max 20 MB).
- View uploaded documents in the list.
- Ask a question (English or Tamil) in the chat box below and inspect the cited file + page sources.

#### Supported files
- **PDF (`.pdf`):** Extracted page by page; citations show the PDF page number.
- **Plain text (`.txt`) & Markdown (`.md`):** Treated as page `1`.
- **PowerPoint (`.pptx`):** Extracted slide by slide; citations show the slide number as `page`.
- **Word (`.docx`):** Split by heading styles into sections. Note: for `.docx` files, the cited `page` number represents the heading section number (`1, 2, 3...`), not a real Word page number.

#### CLI Modes
```bash
# Ingest a file directly from the terminal
dotnet run -- ingest sample-docs/sample-10-pages.pdf

# Ask a question from the terminal
dotnet run -- ask "What is sentence-aware chunking?"
```

#### Run Unit Tests
```bash
dotnet test LocalRagAssistant.Tests
```

#### Build Windows Single-File Release Zip
```powershell
.\publish.ps1
```
Produces `publish/LocalRagAssistant-win-x64.zip` containing `LocalRagAssistant.exe`, `appsettings.json`, and `wwwroot/`.

### 4. Configuration (`appsettings.json`)

All URLs, model names, database path, upload limits, and retrieval settings live in `appsettings.json`:

- `Urls`: `http://localhost:5000`
- `Ollama`: `BaseUrl`, `EmbeddingModel` (`nomic-embed-text`), `ChatModel` (`llama3.1:8b`)
- `Database:ConnectionString`: `Data Source=Data/rag.db`
- `Ingestion`: `TargetChunkWords` (`400`), `OverlapWords` (`50`), `MaxUploadSizeMb` (`20`), `AllowedExtensions`
- `Retrieval`: `TopK` (`5`), `SimilarityThreshold` (`0.55`), `KeywordWeight` (`0.15`)

### 5. Troubleshooting

| Issue | Fix |
|---|---|
| **`Ollama-ah start pannunga.`** | Ollama server is offline. Start Ollama (`ollama serve` or open the Ollama app) and retry. |
| **Port `5000` already in use** | Change `"Urls"` in `appsettings.json` (e.g., `http://localhost:5050`) or run `dotnet run -- --urls http://localhost:5050`. |
| **Unsupported file type / size error** | Only `.pdf`, `.txt`, `.md`, `.pptx`, and `.docx` files up to `20 MB` are supported. |
| **Missing model error from Ollama** | Run `ollama pull nomic-embed-text` and `ollama pull llama3.1:8b`. |
