"""Build the international address seed from GeoNames admin1CodesASCII.txt and admin2Codes.txt."""
import argparse
import gzip
import json
import uuid
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("source", type=Path)
parser.add_argument("output", type=Path)
args = parser.parse_args()
countries = json.loads((Path(__file__).resolve().parents[1] / "src/Dernek.Common/Resources/country-names.json").read_text())
roots = {}
regions = {}
for level, filename in enumerate(("admin1CodesASCII.txt", "admin2Codes.txt"), 1):
    for line in (args.source / filename).read_text().splitlines():
        code, name, _, geoname = line.split("\t")
        country = code.split(".")[0]
        if country == "TR" or country not in countries:
            continue
        node = {"id": str(uuid.uuid5(uuid.NAMESPACE_URL, "https://www.geonames.org/" + geoname)), "name": name}
        if level == 1:
            roots.setdefault(country, []).append(node)
            regions[code] = node
        elif parent := regions.get(code.rsplit(".", 1)[0]):
            parent.setdefault("children", []).append(node)
args.output.write_bytes(gzip.compress(json.dumps(roots, ensure_ascii=False, separators=(",", ":")).encode(), mtime=0))
