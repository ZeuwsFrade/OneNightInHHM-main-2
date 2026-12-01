from pathlib import Path
import os

import pypdfium2 as pdfium
from reportlab.graphics import renderPDF
from reportlab.graphics.charts.barcharts import HorizontalBarChart
from reportlab.graphics.shapes import Drawing, Line, Rect, String
from reportlab.lib.colors import HexColor
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont

from Summarize import RESULTS, read_rows

METRICS = (
    ("gpu_ms", "Время GPU", 1, 3, "мс"),
    ("draw_calls", "Draw calls", 1, 1, ""),
    ("unity_used_peak_mib", "Пик Unity Used Memory", 1, 1, "МиБ"),
    ("scene_first_frame_ms", "Загрузка уровня", 1, 1, "мс"),
    ("process_to_menu_first_frame_ms", "Старт до меню", 1000, 3, "с"),
)
INK = HexColor("#142640")
SECONDARY = HexColor("#456079")
BEFORE = HexColor("#D7E3EF")
AFTER = HexColor("#166C79")
RULE = HexColor("#A9BCCC")

def label(drawing, x, y, value, size=12, color=INK, bold=False):
    drawing.add(String(x, y, value, fillColor=color, fontSize=size,
                       fontName="ArialBold" if bold else "Arial"))

def main():
    fonts = Path(os.environ["WINDIR"]) / "Fonts"
    pdfmetrics.registerFont(TTFont("Arial", fonts / "arial.ttf"))
    pdfmetrics.registerFont(TTFont("ArialBold", fonts / "arialbd.ttf"))
    values = {row["metric"]: (float(row["before"]), float(row["after"]))
              for row in read_rows(RESULTS / "comparison.csv")
              if row["group"] == "release_mean_of_3" and row["before"] and row["after"]}
    axis_max = max(100, *(values[key][1] / values[key][0] * 100 for key, *_ in METRICS))
    drawing = Drawing(748, 326)
    drawing.add(Rect(0, 0, 748, 326, fillColor=HexColor("#FFFFFF"), strokeColor=None))
    label(drawing, 22, 286, "Производительность HHM", 25, bold=True)
    label(drawing, 23, 265, "Windows Release, 1920 × 1080. Среднее по трём прогонам.", 12, SECONDARY)
    for x, color, name in ((23, BEFORE, "До"), (99, AFTER, "После")):
        drawing.add(Rect(x, 233, 14, 10, fillColor=color, strokeColor=None))
        label(drawing, x + 20, 232, name, 12, SECONDARY)

    for index, (key, name, divisor, digits, unit) in enumerate(METRICS):
        before, after = values[key]
        y = 201 - index * 36
        label(drawing, 23, y + 1, name, 13, bold=True)
        for bar_y, value, color in ((y + 3, 100, BEFORE), (y - 5, after / before * 100, AFTER)):
            plot = HorizontalBarChart()
            plot.x, plot.y, plot.width, plot.height = 203, bar_y, 306, 8
            plot.data = [(value,)]
            plot.barWidth = 8
            plot.valueAxis.valueMin = 0
            plot.valueAxis.valueMax = axis_max
            plot.valueAxis.visible = False
            plot.categoryAxis.visible = False
            plot.bars[0].fillColor = color
            plot.bars[0].strokeColor = None
            drawing.add(plot)
        reading = ("{0:.{p}f} → {1:.{p}f} {2}".format(before / divisor, after / divisor, unit, p=digits)
                   .replace(".", ",").strip())
        label(drawing, 526, y + 1, reading, 12)

    drawing.add(Line(23, 36, 725, 36, strokeColor=RULE, strokeWidth=.5))
    label(drawing, 23, 18, "Длина полосы указана относительно исходной версии (100%).", 11, SECONDARY)
    data = renderPDF.drawToString(drawing)
    with pdfium.PdfDocument(data) as document:
        page = document[0]
        bitmap = page.render(scale=2)
        bitmap.to_pil().save(RESULTS / "release-comparison.png")
        bitmap.close()
        page.close()

if __name__ == "__main__":
    main()
