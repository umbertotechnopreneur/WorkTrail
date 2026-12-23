<!-- SPDX-License-Identifier: MIT -->
# Launcher watercolor artwork

These decorative PNG illustrations were generated with the integrated OpenAI `image_gen` tool. They use transparent backgrounds and watercolor edges for the launcher tiles. They are project-authored brand art; see [TRADEMARKS.md](../../../TRADEMARKS.md). The MIT header covers this document, not the artwork.

| Asset | Subject |
| --- | --- |
| world-clocks-v1.png | Three ivory-faced clocks with blue, turquoise and ochre rims |
| calendar-v1.png | An ivory desk calendar with rose-copper rings for the astronomy agenda |
| monthly-calendar-v1.png | Three ivory calendar pages, a gold crescent and a lilac wash for the monthly calendar |
| globe-v1.png | Earth with a blue atmospheric rim |
| day-night-v1.png | Golden sunlight and an indigo crescent Moon |
| local-sky-v1.png | Stars and airy clouds in blue and violet |
| moon-v1.png | A pearly Moon behind horizontal mist |
| world-timesheet-v1.png | A timetable, globe and clock in teal, blue and ochre |

## Monthly calendar generation prompt

I used the built-in `image_gen` tool with `transparent_background: true`. I used the desk calendar and World Timesheet illustrations as visual references when writing the prompt. I copied the generated PNG into the launcher assets without changing its pixels.

```text
Use case: stylized-concept. Create one square RGBA PNG launcher vignette for the monthly calendar in HoldMyTimezone, with true transparent alpha. Paint three ivory paper month pages in a compact fan. The front page is large and nearly face-on, with a clear seven-column monthly grid and two muted rose date squares. The two neighboring pages are offset behind it to the left and right, with just enough grid visible to suggest adjacent months. A small ochre crescent and a restrained dusty-lilac watercolor wash sit beside the pages. Match a delicate hand-painted watercolor launcher set: cold-pressed paper texture within the objects, warm ivory, rose-copper and dusty violet pigments, selective fine ink lines, natural pigment blooms and soft irregular edges. Strong compact silhouette legible at 40 pixels. Fill about 80 percent of the square and keep all margins transparent. No text, numerals, letters, logos, watermark, rectangular backdrop, checkerboard, UI screenshot, clock or globe.
```

## World Timesheet generation prompt

Built-in `image_gen`, `transparent_background: true`. The generated PNG is used unchanged.

Use case: stylized-concept. Asset: World Timesheet launcher watercolor vignette for a native Windows desktop application. Create one square RGBA PNG on a genuinely transparent background. Delicate hand-painted watercolor with pigment blooms, selective fine details and irregular soft edges. Subject: an ivory paper timetable sheet angled slightly, with five clearly spaced vertical columns of teal, blue and muted warm gold time blocks, accompanied by a small blue-and-ochre globe and one elegant small analog clock. Evoke comparing local times across cities and a printable schedule, not activity tracking. Cohesive clustered composition readable at 120 pixels, center 65 percent filled, airy watercolor washes dissolving to transparent alpha before all canvas edges. Ivory paper, indigo and turquoise ink, restrained ochre accents consistent with watercolor world clock illustrations. No words, letters, numerals, logos, rectangular background, opaque paper backdrop, drawn checkerboard or UI screenshot. Artwork only.
