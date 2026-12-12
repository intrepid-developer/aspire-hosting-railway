"""Generate or check the interactive examples using local Aspire publish output."""
import argparse
import json
from pathlib import Path
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "site" / "examples.json"
SAMPLES = ("Playground", "Databases", "Website", "Functions")


def publish(name, output):
    project = ROOT / "samples" / f"{name}.AppHost"
    subprocess.run([
        "aspire", "publish", "--non-interactive", "--apphost",
        str(project / f"{project.name}.csproj"), "-o", str(output)
    ], cwd=project, check=True)
    plan = json.loads((output / "railway" / "railway-plan.json").read_text())
    # Publish only the public sample plans. Never copy deployment state,
    # .env files, resolved credentials or unrelated build output into the site.
    for service in plan["services"]:
        for key, value in service["environment"].items():
            if key.startswith("ConnectionStrings__"):
                if "${{" in value or value.startswith("railway-bucket://"):
                    continue
            if name == "Functions" and (key, value) == ("DATA_DIR", "/data"):
                continue
            if (key, value) not in {
                ("OTEL_DOTNET_EXPERIMENTAL_OTLP_RETRY", "in_memory"),
                ("ASPNETCORE_FORWARDEDHEADERS_ENABLED", "true"),
            }:
                raise ValueError(f"Review new public environment value for {name} / {key}")
    return {"source": (project / "AppHost.cs").read_text(), "plan": plan}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="fail if examples.json is stale")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory() as work:
        examples = {name: publish(name, Path(work) / name) for name in SAMPLES}
    content = json.dumps(examples, indent=2) + "\n"
    if args.check:
        if OUTPUT.read_text() != content:
            raise SystemExit("Site examples changed. Run python3 scripts/site-examples.py and review the diff.")
    else:
        OUTPUT.write_text(content)


if __name__ == "__main__":
    main()
