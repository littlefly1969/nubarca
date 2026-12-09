// Metro bundles only what lives inside tv/ (watchFolders are not widened), so
// any import that survives TypeScript's type erasure and points outside tv/
// breaks the OTA bundle at release time. 0.4.22 and 0.4.23 shipped exactly that
// with green CI. Types from packages/contracts are fine: they vanish before
// Metro sees the file. Values must be mirrored inside tv/.
//
// This reads the real syntax tree rather than lines, so multi-line imports,
// re-exports, `export *`, dynamic import() and require() are all seen.
import { readFileSync, readdirSync, statSync } from 'node:fs';
import { dirname, join, relative, resolve, sep } from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const ts = require('typescript');

const tvRoot = resolve(import.meta.dirname, '..');
const SOURCE = /\.(?:[cm]?js|jsx|tsx?)$/;
const TEST = /\.test\.[cm]?[jt]sx?$/;

function leavesRoot(file, specifier, root) {
  if (!specifier.startsWith('.')) return false;
  const target = resolve(dirname(file), specifier);
  return target !== root && !target.startsWith(root + sep);
}

function erasedImport(node) {
  const clause = node.importClause;
  if (!clause) return false; // side-effect import: always reaches Metro
  if (clause.isTypeOnly) return true;
  if (clause.name) return false; // default binding is a value
  const bindings = clause.namedBindings;
  if (!bindings) return false;
  if (ts.isNamespaceImport(bindings)) return false;
  return bindings.elements.length > 0 && bindings.elements.every((element) => element.isTypeOnly);
}

function erasedExport(node) {
  if (node.isTypeOnly) return true;
  const clause = node.exportClause;
  if (!clause || !ts.isNamedExports(clause)) return false; // export * / export * as ns
  return clause.elements.length > 0 && clause.elements.every((element) => element.isTypeOnly);
}

/** Runtime references from `source` (named `file`) that resolve outside `root`. */
export function runtimeImportsOutside(file, source, root = tvRoot) {
  const sf = ts.createSourceFile(file, source, ts.ScriptTarget.Latest, true,
    file.endsWith('x') ? ts.ScriptKind.TSX : ts.ScriptKind.TS);
  const offenders = [];
  const report = (specifierNode) => {
    const specifier = specifierNode.text;
    if (leavesRoot(file, specifier, root)) {
      const { line } = sf.getLineAndCharacterOfPosition(specifierNode.getStart(sf));
      offenders.push({ line: line + 1, specifier });
    }
  };
  const visit = (node) => {
    if (ts.isImportDeclaration(node) && ts.isStringLiteral(node.moduleSpecifier)) {
      if (!erasedImport(node)) report(node.moduleSpecifier);
    } else if (ts.isExportDeclaration(node) && node.moduleSpecifier && ts.isStringLiteral(node.moduleSpecifier)) {
      if (!erasedExport(node)) report(node.moduleSpecifier);
    } else if (ts.isImportEqualsDeclaration(node) && ts.isExternalModuleReference(node.moduleReference)) {
      if (!node.isTypeOnly && ts.isStringLiteral(node.moduleReference.expression)) report(node.moduleReference.expression);
    } else if (ts.isCallExpression(node) && node.arguments.length > 0 && ts.isStringLiteralLike(node.arguments[0])) {
      const callee = node.expression;
      if (callee.kind === ts.SyntaxKind.ImportKeyword
          || (ts.isIdentifier(callee) && callee.text === 'require')) report(node.arguments[0]);
    }
    // import('x').T in a type position is an ImportTypeNode: erased, not visited as a call.
    ts.forEachChild(node, visit);
  };
  visit(sf);
  return offenders;
}

/** Every bundled source file of the TV app (App, index, src/**), tests excluded. */
export function bundledSources(root = tvRoot) {
  const files = ['App.tsx', 'index.js'].map((name) => join(root, name));
  const walk = (dir) => {
    for (const name of readdirSync(dir)) {
      const path = join(dir, name);
      if (statSync(path).isDirectory()) walk(path);
      else if (SOURCE.test(name) && !TEST.test(name) && !name.endsWith('.d.ts')) files.push(path);
    }
  };
  walk(join(root, 'src'));
  return files;
}

export function scanTvApp(root = tvRoot) {
  return bundledSources(root).flatMap((file) =>
    runtimeImportsOutside(file, readFileSync(file, 'utf8'), root)
      .map((hit) => `${relative(root, file)}:${hit.line} ${hit.specifier}`));
}
