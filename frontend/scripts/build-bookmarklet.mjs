import { build } from "esbuild";
import { writeFile } from "node:fs/promises";
import { resolve } from "node:path";
import { fileURLToPath } from "node:url";

const repositoryRoot = resolve(fileURLToPath(new URL("../..", import.meta.url)));
const sourceFile = resolve(repositoryRoot, "bookmarklet", "source.js");
const outputFile = resolve(repositoryRoot, "bookmarklet", "bookmarklet.txt");
const { outputFiles } = await build({
  entryPoints: [sourceFile],
  bundle: true,
  format: "iife",
  target: "es2020",
  minify: true,
  legalComments: "none",
  write: false,
});

await writeFile(outputFile, `javascript:${outputFiles[0].text.trim()}\n`, "utf8");
console.info(`Built ${outputFile}`);
