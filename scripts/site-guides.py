"""Render the public Markdown guides into the standalone site. Requires markdown-it-py==4.3.0."""
import argparse
from html import escape
import json
from pathlib import Path
import re
from urllib.parse import urldefrag

from markdown_it import MarkdownIt

ROOT = Path(__file__).resolve().parents[1]
SITE = ROOT / "site"
REPO = "https://github.com/intrepid-developer/aspire-hosting-railway"
LIVE = "https://aspire-railway.intrepid-developer.com/"
# Explicit public inputs only. The first document in each group is its landing page.
GROUPS = {
    "Learn": [
        ("getting-started", "Getting started", "book", "docs/quickstart.md"),
        ("examples", "Examples", "brackets", "samples/README.md"),
        ("apphost", "AppHost setup", "file", "docs/getting-started.md"),
        ("publish-and-deploy", "Publish and deploy", "launch", "docs/publish-and-deploy.md"),
    ],
    "Reference": [
        ("packages", "Packages", "box", "README.md"),
        ("service-sources", "Service sources", "layers", "docs/service-sources.md"),
        ("websites-and-databases", "Websites and databases", "window", "docs/websites-and-databases.md"),
        ("storage", "Storage", "database", "docs/storage.md"),
        ("graphql", "GraphQL", "graph", "docs/graphql.md"),
        ("railway-api-audit", "API coverage", "file", "docs/railway-api-audit.md"),
    ],
}
PAGES = {src: slug + ".html" for group in GROUPS.values() for slug, _, _, src in group}
MARKDOWN = MarkdownIt("commonmark", {"html": False}).enable("table")


def source_text(src):
    text = (ROOT / src).read_text()
    if src == "README.md":
        packages = text.split("## Packages\n")[1].split("\n## ")[0]
        return ("# Packages\n\nChoose the core hosting package for your AppHost, then add the integrations "
                "your services use. Each package name links to NuGet.\n\n## NuGet packages\n" + packages +
                "\n## Upgrade notes\n\n" + text.split("## Status\n")[1].split("\n## ")[0])
    if src == "samples/README.md":
        return text.split("## Maintain the explorer")[0]
    if src == "docs/getting-started.md":
        return text.replace("# Getting started", "# AppHost setup", 1)
    if src == "docs/quickstart.md":
        if (ROOT / "samples/Website.AppHost/AppHost.cs").read_text() not in text:
            raise ValueError("Refresh the Website sample in docs/quickstart.md")
    return text


def link(src, href):
    if href.startswith(LIVE + "#"):
        return "./" + href[len(LIVE):]
    if href.startswith(("https://", "http://", "#")):
        return href
    path, fragment = urldefrag(href)
    target = (ROOT / src).parent.joinpath(path).resolve()
    relative = target.relative_to(ROOT).as_posix()
    if not target.exists():
        raise ValueError(f"Missing link from {src} to {relative}")
    url = PAGES.get(relative) if relative != "README.md" else None
    if not url:
        url = REPO + ("/tree/main/" if target.is_dir() else "/blob/main/") + relative
    return url + ("#" + fragment if fragment else "")


def render(src, index):
    tokens = MARKDOWN.parse(source_text(src))
    toc = []
    description = ""
    for i, token in enumerate(tokens):
        if token.type == "heading_open" and token.tag in ("h1", "h2", "h3"):
            title = tokens[i+1].content.replace("`", "")
            anchor = re.sub(r"[^a-z0-9 -]", "", title.lower()).replace(" ", "-")
            token.attrSet("id", anchor)
            if token.tag == "h2":
                toc.append(f'<a href="#{anchor}">{escape(title)}</a>')
            if token.tag == "h1":
                page = title
            url = PAGES[src] + ("#" + anchor if token.tag != "h1" else "")
            index.append(dict(page=page, title=title, url=url, text=""))
        elif token.type in ("inline", "fence"):
            for child in token.children or []:
                if child.type == "link_open":
                    child.attrSet("href", link(src, child.attrGet("href")))
            if tokens[i - 1].type != "heading_open":
                index[-1]["text"] += " " + token.content
                if not description and token.type == "inline":
                    description = "".join(child.content for child in token.children)
    html = MARKDOWN.renderer.render(tokens, MARKDOWN.options, {})
    html = html.replace("<table>", '<div class="table" tabindex="0"><table>').replace("</table>", "</table></div>")
    return page, description, html, "\n".join(toc)


def sidebar(current):
    links = []
    for group, entries in GROUPS.items():
        links.append(f"<h2>{group}</h2>")
        for slug, title, icon, _ in entries:
            active = ' aria-current="page"' if current == slug else ""
            links.append(f'<a href="{slug}.html"{active}><svg><use href="#{icon}"/></svg>{title}</a>')
    return "\n".join(links)


def generate():
    layout = (SITE / "index.html").read_text()
    header, rest = layout.split('<main id="main">')
    footer = rest.split("</main>")[1]
    index = []
    for entries in GROUPS.values():
        for slug, _, _, src in entries:
            title, description, body, toc = render(src, index)
            tab = "examples" if slug == "examples" else entries[0][0]
            head = header.replace(' aria-current="page"', "").replace(
                f'href="{tab}.html"', f'href="{tab}.html" aria-current="page"')
            head = head.replace("<title>", f"<title>{escape(title)} · ")
            meta = f'<meta name="description" content="{escape(description[:160])}">'
            head = re.sub(r'<meta name="description".*?>', lambda _: meta, head)
            yield PAGES[src], f"""<!doctype html>
<!-- Generated by scripts/site-guides.py from {src} and site/index.html. -->
{head.split(chr(10), 1)[1]}<main id="main" class="docs wrap">
    <details class="sidebar" open>
      <summary>Browse documentation</summary>
      <nav aria-label="Documentation">{sidebar(slug)}</nav>
    </details>
    <article>
{body}
      <a class="edit" href="{REPO}/blob/main/{src}">View source on GitHub <svg><use href="#out"/></svg></a>
    </article>
    <nav class="toc" aria-label="On this page"><h2>On this page</h2>{toc}</nav>
  </main>{footer}"""
    for entry in index:
        entry["text"] = " ".join(entry["text"].split())
    yield "search.json", json.dumps(index, ensure_ascii=False, indent=2) + "\n"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    output = dict(generate())
    if set(SITE.glob("*.html")) - {SITE / "index.html", *(SITE / name for name in output)}:
        raise SystemExit("Remove obsolete generated HTML files from site/")
    for name, content in output.items():
        path = SITE / name
        if args.check:
            if not path.exists() or path.read_text() != content:
                raise SystemExit(f"{name} is stale. Run python3 scripts/site-guides.py")
        else:
            path.write_text(content)
