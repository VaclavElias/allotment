// Compiles Styles/custom.scss, Bootstrap's Sass with Allotment's colours, the way Bootstrap builds its own CSS:
// Sass, then PostCSS for the `--bs-` prefix of the custom properties and the vendor prefixes, then Lightning CSS
// to minify. Run it from src/Allotment.Web with `npm run css`; `npm run css:check` writes nothing and fails when
// the committed files are not what the sources give.

import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import * as sass from 'sass'
import postcss from 'postcss'
import prefixCustomProperties from 'postcss-prefix-custom-properties'
import autoprefixer from 'autoprefixer'
import browserslist from 'browserslist'
import { transform, browserslistToTargets, Features } from 'lightningcss'

const projectDirectory = path.dirname(path.dirname(fileURLToPath(import.meta.url)))
const modulesDirectory = path.join(projectDirectory, 'node_modules')
const source = path.join(projectDirectory, 'Styles', 'custom.scss')
const outputDirectory = path.join(projectDirectory, 'wwwroot', 'css')
const isCheck = process.argv.includes('--check')

// The browsers Bootstrap supports, from the file its package brings: its floors keep light-dark() as it is written.
const browsers = browserslist(undefined, { path: path.join(modulesDirectory, 'bootstrap') })

// Autoprefixer prefixes `transition` inside the range input's thumb rules because their selector is prefixed;
// the plain declaration is always there too, so Bootstrap drops the prefixed one, and so does this.
const removeRedundantPrefixes = {
  postcssPlugin: 'remove-redundant-prefixes',
  OnceExit(root) {
    root.walkDecls(declaration => {
      if (declaration.prop === '-webkit-transition' || declaration.prop === '-moz-transition') {
        declaration.remove()
      }
    })
  }
}

const compiled = sass.compile(source, { style: 'expanded', loadPaths: [modulesDirectory] })

const prefixed = await postcss([
  prefixCustomProperties({ prefix: 'bs-', ignore: [/^--bs-/] }),
  autoprefixer({ cascade: false, overrideBrowserslist: browsers }),
  removeRedundantPrefixes
]).process(compiled.css, { from: source, map: false })

for (const warning of prefixed.warnings()) {
  console.warn(warning.toString())
}

const minified = transform({
  filename: 'allotment.css',
  code: Buffer.from(prefixed.css),
  minify: true,
  targets: browserslistToTargets(browsers),
  // Never lowered: its stand-in breaks the dark mode that data-bs-theme sets.
  exclude: Features.LightDark
})

// The repository's files have CRLF line endings and end on their last character.
const withRepositoryLineEndings = text => text.replace(/\r\n/g, '\n').trimEnd().replace(/\n/g, '\r\n')

const files = {
  'allotment.css': withRepositoryLineEndings(prefixed.css),
  'allotment.min.css': withRepositoryLineEndings(minified.code.toString())
}

// Every value of the Colour enum needs its theme and its main-colour rule, or what a user coloured is not painted.
const enumSource = fs.readFileSync(path.join(projectDirectory, '..', 'Allotment.Domain', 'Colour.cs'), 'utf8')
const enumBody = enumSource.slice(enumSource.indexOf('{', enumSource.indexOf('enum Colour')) + 1, enumSource.lastIndexOf('}'))
const colours = enumBody.split(',').map(name => name.trim().toLowerCase()).filter(name => name !== '')
const unpainted = colours.filter(colour => !prefixed.css.includes(`.theme-${colour} {`) || !prefixed.css.includes(`[data-primary=${colour}] {`))

if (colours.length === 0 || unpainted.length > 0) {
  console.error(`Styles/custom.scss has no colour for these values of the Colour enum: ${unpainted.join(', ') || 'none was read from Colour.cs'}.`)
  process.exit(1)
}

// A checkout may have either line ending, so the comparison takes no notice of them.
const withoutCarriageReturns = text => text.replace(/\r\n/g, '\n')

let isStale = false

for (const [name, content] of Object.entries(files)) {
  const file = path.join(outputDirectory, name)

  if (!isCheck) {
    fs.mkdirSync(outputDirectory, { recursive: true })
    fs.writeFileSync(file, content)
    console.log(`${name}: ${(Buffer.byteLength(content) / 1024).toFixed(0)} KB`)
  } else if (!fs.existsSync(file) || withoutCarriageReturns(fs.readFileSync(file, 'utf8')) !== withoutCarriageReturns(content)) {
    console.error(`${name} is not what Styles/custom.scss gives: run "npm run css" and commit the result.`)
    isStale = true
  }
}

// Bootstrap's script, which App.razor loads, and its map: the package's own, copied as they are, so the script
// is of the version the stylesheet is compiled from.
const scriptSource = path.join(modulesDirectory, 'bootstrap', 'dist', 'js')
const scriptDirectory = path.join(projectDirectory, 'wwwroot', 'lib', 'bootstrap', 'js')

for (const name of ['bootstrap.bundle.min.js', 'bootstrap.bundle.min.js.map']) {
  const file = path.join(scriptDirectory, name)
  const content = fs.readFileSync(path.join(scriptSource, name), 'utf8')
  const isSame = fs.existsSync(file) && withoutCarriageReturns(fs.readFileSync(file, 'utf8')) === withoutCarriageReturns(content)

  if (!isCheck && !isSame) {
    fs.mkdirSync(scriptDirectory, { recursive: true })
    fs.copyFileSync(path.join(scriptSource, name), file)
    console.log(`${name}: copied from the bootstrap package`)
  } else if (isCheck && !isSame) {
    console.error(`${name} is not the bootstrap package's: run "npm run css" and commit the result.`)
    isStale = true
  }
}

if (isStale) {
  process.exit(1)
}

if (isCheck) {
  console.log('The compiled stylesheets and Bootstrap\'s script are up to date.')
}