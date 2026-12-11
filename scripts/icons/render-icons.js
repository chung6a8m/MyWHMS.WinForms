"use strict";

const fs = require("node:fs");
const path = require("node:path");
const { createHash } = require("node:crypto");

const [modulePath, manifestPath, outputDirectory, update] = process.argv.slice(2);
const { Resvg } = require(path.resolve(modulePath));
const manifest = JSON.parse(fs.readFileSync(manifestPath, "utf8"));
const hash = bytes => createHash("sha256").update(bytes).digest("hex");
const sourceRoot = path.join(path.dirname(manifestPath), "Source");
const prefix = "MyWHMS.WinForms.Resources.Icons.";

const rendered = new Map();
for (const icon of manifest.icons) {
  const source = fs.readFileSync(path.join(sourceRoot, icon.sourceFile));
  if (hash(source) !== icon.sourceSha256) {
    throw new Error("Original SVG digest differs for " + icon.id);
  }

  const outputs = [];
  for (const [variant, ink] of Object.entries(manifest.export.ink)) {
    const svg = source.toString("utf8").replaceAll("#212121", ink);
    for (const size of manifest.export.pixelSizes) {
      const name = icon.assetStem + "_" + variant + "_" + size + ".png";
      const options = { fitTo: { mode: "width", value: size }, font: { loadSystemFonts: false } };
      const bytes = new Resvg(svg, JSON.stringify(options)).render().asPng();
      outputs.push({ name, resource: prefix + name, variant, size, sha256: hash(bytes) });
      if (rendered.has(name)) throw new Error("Duplicate PNG name " + name);
      rendered.set(name, bytes);
    }
  }
  if (update !== "True" && JSON.stringify(outputs) !== JSON.stringify(icon.outputs)) {
    throw new Error("Rendered digests differ for " + icon.id);
  }
  icon.outputs = outputs;
}

fs.mkdirSync(outputDirectory, { recursive: true });
for (const [name, bytes] of rendered) fs.writeFileSync(path.join(outputDirectory, name), bytes);
if (update === "True") fs.writeFileSync(manifestPath, JSON.stringify(manifest, null, 2) + "\n");
