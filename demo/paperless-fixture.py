"""Serve synthetic Paperless-ngx search data over loopback using Python 3."""

import json
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlsplit


METADATA = {
    "/api/tags/": [{"id": 3, "name": "Home"}, {"id": 4, "name": "Archive"}],
    "/api/document_types/": [{"id": 1, "name": "Invoice"}, {"id": 2, "name": "Note"}],
    "/api/correspondents/": [
        {"id": 5, "name": "Northwind Studio"},
        {"id": 6, "name": "Pine Workshop"},
    ],
}

# ID, title, creation date, document type, tag, correspondent.
DOCUMENTS = [
    (105, "Pine Workshop - July invoice", "2025-07-01", 1, 3, 6),
    (104, "Pine Workshop - Materials invoice", "2025-06-30", 1, 3, 6),
    (103, "Botany field notes", "2025-06-12", 2, 4, 6),
    (102, "Northwind Studio - Design invoice", "2025-06-01", 1, 3, 5),
    (101, "Northwind Studio - May invoice", "2025-05-31", 1, 3, 5),
]


def search_documents(query):
    rows = []
    for doc_id, title, created, kind, tag, correspondent in DOCUMENTS:
        if (
            query.get("document_type__id", str(kind)) != str(kind)
            or query.get("correspondent__id", str(correspondent)) != str(correspondent)
            or query.get("tags__id__all", str(tag)) != str(tag)
            or not query.get("created__date__gte", "") <= created <= query.get("created__date__lte", "9999")
            or query.get("title_content", "").casefold() not in title.casefold()
            or str(doc_id) not in query.get("id__in", str(doc_id)).split(",")
        ):
            continue

        row = {"id": doc_id, "title": title}
        if query.get("fields") != "id,title":
            row.update(created=created, document_type=kind, tags=[tag], correspondent=correspondent)
        rows.append(row)
    return rows


class SearchFixture(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.headers.get("Authorization") != "Token demo-only":
            self.send_error(401)
            return

        url = urlsplit(self.path)
        if url.path == "/api/documents/":
            query = {key: values[0] for key, values in parse_qs(url.query).items()}
            rows = search_documents(query)
        else:
            rows = METADATA.get(url.path)
        if rows is None:
            self.send_error(404)
            return

        body = json.dumps({"count": len(rows), "next": None, "previous": None, "results": rows}).encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


if __name__ == "__main__":
    with ThreadingHTTPServer(("127.0.0.1", 48329), SearchFixture) as server:
        print("Synthetic search demo at http://127.0.0.1:48329 (token: demo-only)", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
