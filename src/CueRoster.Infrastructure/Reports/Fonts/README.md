# Report font

Inter 4.1 by Rasmus Andersson and the Inter Project Authors
(<https://github.com/rsms/inter>), under the SIL Open Font License 1.1
(`OFL.txt`). It is built into the assembly so every computer prints the
reports the same way.

The four weights are cut down to Latin letters, punctuation and a few
symbols (about 53 KB each instead of 410 KB), because the PDF backend embeds
the whole font file: without the cut every report would be close to 1 MB.
Names in other scripts fall back to a system font (see `PdfFonts`).

Made from `extras/ttf/Inter-<Weight>.ttf` of the Inter 4.1 release with
fontTools:

```sh
pyftsubset Inter-Regular.ttf --output-file=Inter-Regular.ttf \
  --unicodes="U+0020-007E,U+00A0-024F,U+02C6,U+02C7,U+02D8-02DD,U+1E00-1EFF,U+2000-206F,U+20AC,U+2116,U+2122,U+2190-2193,U+2212,U+2215,U+2713" \
  --layout-features='' --no-hinting --desubroutinize --name-IDs='*' --name-languages='*'
```

(likewise for SemiBold, Bold and ExtraBold).
