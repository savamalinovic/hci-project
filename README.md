# Paperless Desktop

Paperless Desktop is a C# / WPF Windows client for [Paperless-ngx](https://docs.paperless-ngx.com/). Browse documents in a table or as cards, filter by keyword, tag, correspondent, or document type, and open documents in a preview with PDF pages and available OCR text.

**Natural-language search** turns an English or Serbian Latin query into editable filters. You review the interpretation before the app searches your Paperless library.

## Try a search

1. Open **Natural language search**, select **Local parser**, and enter **“Nađi račune iz juna 2025.”** (“Find invoices from June 2025.”). **Try example** fills in the query in your interface language.
2. Click **Interpret**. With an `Invoice` document type and no similarly named tag, expect **Type = Invoice**, **Date from = 2025-06-01**, and **Date to = 2025-06-30**. Both dates are inclusive and apply to the document's creation date.
3. Review or edit the filters, then click **Search** to run them against Paperless-ngx. Document types, tags, and correspondents come from your server. If you have no invoice type, try **“Find documents from June 2025.”** for a date-only search.

## Quick start

You need Windows 10 (build 19041 or later) or Windows 11, the .NET 8 SDK, and a reachable Paperless-ngx server with an account that can read its documents and metadata. [Download the .NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

Run this command from the repository root.

```powershell
dotnet run --project PaperlessDesktop
```

1. Enter the base URL you use to open Paperless-ngx, such as `http://localhost:8000` for a local instance or `https://paperless.example.com` for a hosted instance. Enter it in **Server address** or set `PAPERLESS_SERVER_URL` before launch. The app appends the API path.
2. In the Paperless-ngx web UI, open your user menu → **My Profile**. Copy your API token, or generate one there if needed. Paste it into **API token** in the desktop app and click **Load documents**. The app keeps the token for the session. [Paperless-ngx API authentication](https://docs.paperless-ngx.com/api/#authorization)
3. If the app opens in Serbian, choose **Podešavanja → Jezik → English**. Once documents load, follow the example above. The local parser needs the Paperless connection to load metadata and run the search and works without a Gemini key.

### Demo with synthetic documents

If you don't have a Paperless-ngx instance, run the search fixture in a second terminal with Python 3.

```powershell
python demo/paperless-fixture.py
```

Connect the desktop app to `http://127.0.0.1:48329` with the demo token `demo-only`. The fixture serves five synthetic records and implements the list and filter endpoints used by this demo. The June invoice example returns two records, dated June 1 and June 30. Change the start date to June 2 before searching to see only the June 30 invoice.

![WPF search dialog showing the local parser's editable Invoice filter and June 1–30, 2025 date range](demo/natural-language-search.jpg)

## Search modes and data

| Mode | How it interprets a query |
| --- | --- |
| **Local parser** | Runs rules in the desktop app. It recognizes common dates and relative periods, matches known metadata names, and can carry remaining words into a literal keyword filter. It flags unsupported or ambiguous parts for review. |
| **Gemini** | Sends the query to Google's Gemini API and validates the returned structured filters against the available Paperless metadata. Set `GEMINI_API_KEY` in the environment before launch. Optionally set `GEMINI_MODEL` to override the default model, `gemini-3.5-flash-lite`. |

In Gemini mode, each interpretation request includes the query, today's local date, and the available tag, correspondent, and document-type IDs and names. The Gemini key authenticates the request to Google. File downloads, OCR retrieval, and Paperless token authentication use the Paperless connection.

**Send up to 250 document titles and IDs to Gemini** is off when you open the search window. Turning it on includes a partial catalog of up to 250 Paperless document IDs and their titles, fetched in descending ID order. Gemini can propose up to 50 of those documents for a topical query such as “Find books about plants.” You can deselect candidates before searching. The catalog contains IDs and titles only.

## Demo verification

The WPF app loaded the synthetic records and returned two results after **Try example → Interpret → Search** in local mode. Additional checks ran the C# interpreters and Paperless client against the same fixture, with live `gemini-3.5-flash-lite` calls for Gemini. Paperless-side behavior was verified with fixture endpoints.

| Mode and query | Observed behavior |
| --- | --- |
| Local parser · “Nađi račune iz juna 2025.” | Proposed `Invoice` and June 1–30, 2025. Both boundary dates matched. Editing the start date to June 2 left one result. |
| Local parser · “Find documents from 2025-06-30.” | Used June 30 for both date bounds and returned one record. |
| Local parser · “Find invoices from June or July 2025.” | Flagged the query for review, proposed `Invoice`, left the date fields empty, and kept `or` as a literal keyword. Clear that keyword and set the intended dates before searching. |
| Gemini · “Nađi račune iz juna 2025.” | With title sharing off, proposed the same type and dates and returned the two June invoices. |
| Gemini · “Find documents about plants and botany.” | With title sharing on, proposed the synthetic **Botany field notes** record. |

## Project documentation

The [HCI analysis (PDF, Serbian)](HCI_Analiza.pdf) compares the web and desktop workflows and documents the design and evaluation of natural-language search.
