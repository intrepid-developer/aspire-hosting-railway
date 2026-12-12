"""Check Railway documents and input fields against a local CLI schema. No network access."""

import csv
import json
import re
import sys
from pathlib import Path

from graphql import GraphQLNonNull, build_client_schema, parse, validate

source = Path(__file__).resolve().parents[1] / "src/Aspire.Hosting.Railway/GraphQL"
snapshot = json.loads(Path(sys.argv[1]).read_text())
# The CLI snapshot deprecates Team.id on an implementation of Node.
# Validate our documents against the supplied types, without linting upstream.
schema = build_client_schema(snapshot["data"], assume_valid=True)
documents = (source / "RailwayGraphQLOperations.cs").read_text()
models = (source / "RailwayGraphQLModels.cs").read_text()
used = set()
errors = []
for name, body in re.findall(r'public const string (\w+) = """(.*?)"""', documents, re.S):
    document = parse(body)
    errors.extend(f"{name}: {issue}" for issue in validate(schema, document))
    for operation in document.definitions:
        for field in operation.selection_set.selections:
            used.add((operation.operation.value, field.name.value))

if not used or len(used) != documents.count("public const string "):
    errors.append("Expected one distinct root field per operation constant.")

inputs = 0
for name, body in re.findall(r"(?:public|internal) sealed class (\w+Input)\s*\{(.*?)\n\}", models, re.S):
    if name == "EnvironmentConfigInput":  # JSON scalar, not a GraphQL input object
        continue
    inputs += 1
    fields = schema.get_type(name).fields
    sent = set(re.findall(r'JsonPropertyName\("([^"]+)"\)', body))
    for key in sent - fields.keys():
        errors.append(f"Unknown field {name}.{key}")
    for key in fields.keys() - sent:
        if isinstance(fields[key].type, GraphQLNonNull):
            errors.append(f"Missing required field {name}.{key}")

if errors:
    sys.exit("\n".join(errors))

print(f"Validated {len(used)} documents and field names on {inputs} input models.", file=sys.stderr)
writer = csv.writer(sys.stdout, lineterminator="\n")
writer.writerow(["Root", "Field", "Return type", "Arguments", "Deprecated", "In client"])
for root in (schema.query_type, schema.mutation_type, schema.subscription_type):
    for name, field in sorted(root.fields.items()):
        args = ", ".join(f"{key}: {arg.type}" for key, arg in field.args.items())
        used_here = (root.name.lower(), name) in used
        writer.writerow([root.name, name, field.type, args, bool(field.deprecation_reason), used_here])
