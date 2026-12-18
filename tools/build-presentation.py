# -*- coding: utf-8 -*-
"""
Сборка презентации «Флора» (PowerPoint, 16:9) средствами python-pptx.

Запуск из корня репозитория:
    <python> tools/build-presentation.py

Что делает:
- читает речь из docs/report/doklad.md (блоки «### Слайд N. ...»)
  и кладёт её в заметки докладчика к слайду N;
- читает скриншоты из docs/report/img/ (сняты с реального приложения);
- пишет docs/report/prezentaciya.pptx и печатает сводку (слайды, слова,
  ориентировочный тайминг).
"""
from __future__ import annotations

import math
import re
import sys
from pathlib import Path

from PIL import Image, ImageFont
from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.enum.text import MSO_ANCHOR, MSO_AUTO_SIZE, PP_ALIGN
from pptx.oxml.ns import qn
from pptx.util import Emu, Inches, Pt
from lxml import etree

ROOT = Path(__file__).resolve().parent.parent
DOCS = ROOT / "docs" / "report"
IMG_DIR = DOCS / "img"
OUT = DOCS / "prezentaciya.pptx"
SPEECH = DOCS / "doklad.md"

# ---------------------------------------------------------------- палитра
CREAM = "FAF6EF"      # фон слайдов
PAPER = "FFFFFF"      # карточки
INK = "1E2A24"        # основной текст
MUTED = "5E6B63"      # вторичный текст
GREEN = "1B4230"      # тёмно-зелёный (титул, акцентные карточки)
GREEN2 = "2E6B50"     # зелёный средний (заголовки, линии)
GREEN_LINE = "3C6651" # линии на тёмном
ROSE = "B24C5A"       # акцент (розовый)
GOLD = "C69A4C"       # золотой (линии, номера)
GOLD_DARK = "9A6F2A"  # текст «скоро завяжет» на светлом
SAND = "E4D9C5"       # тонкие рамки
PALE = "F1E8D8"       # светлые плашки
DARK_OVAL = "214C38"  # круг на титуле
SUB_CARD = "F7F2E7"   # вложенные карточки на схеме
LIGHT = "CBD9CD"      # светлый текст на тёмном
GOLD_LIGHT = "D8B36A" # подпись на тёмном

BODY = "Segoe UI"
HEAD = "Georgia"
MONO = "Consolas"

SW, SH = 13.333, 7.5
TOTAL_SLIDES = 13


def rgb(h: str) -> RGBColor:
    return RGBColor.from_string(h)


_FONT_FILES = {"georgia": "georgiab.ttf", "georgia-regular": "georgia.ttf",
               "segoe": "segoeuib.ttf", "consolas": "consolab.ttf"}
_measure_cache: dict[str, ImageFont.FreeTypeFont] = {}


def text_width_in(text: str, font_key: str, size_pt: float) -> float:
    """Ширина строки в дюймах по реальным метрикам шрифта Windows (для подгонки заголовков)."""
    try:
        f = _measure_cache.get(font_key)
        if f is None:
            f = ImageFont.truetype(str(Path(r"C:\Windows\Fonts") / _FONT_FILES[font_key]), 100)
            _measure_cache[font_key] = f
        return f.getlength(text) / 100.0 * size_pt / 72.0
    except Exception:
        return len(text) * 0.56 * size_pt / 72.0


def fit_size(text: str, font_key: str, max_width_in: float, start: float, minimum: float) -> float:
    """Наибольший кегль из шага 0,5 pt, при котором строка помещается в max_width_in."""
    size = start
    while size > minimum and text_width_in(text, font_key, size) > max_width_in:
        size -= 0.5
    return size


# ---------------------------------------------------------------- речь
def load_speech() -> dict[int, str]:
    text = SPEECH.read_text(encoding="utf-8")
    part = text.split("## Речь", 1)[1].split("## Что делать", 1)[0]
    blocks: dict[int, str] = {}
    for chunk in re.split(r"^### ", part, flags=re.M)[1:]:
        lines = chunk.splitlines()
        m = re.match(r"Слайд\s+(\d+)\.", lines[0].strip())
        if not m:
            continue
        body = "\n".join(lines[1:]).strip()
        blocks[int(m.group(1))] = re.sub(r"\s*\n\s*", " ", body)
    return blocks


def word_count(s: str) -> int:
    return len(re.findall(r"[\w\-]+", s, flags=re.U))


SPEECH_BLOCKS = load_speech()
assert len(SPEECH_BLOCKS) == TOTAL_SLIDES, f"ожидалось {TOTAL_SLIDES} блоков речи, найдено {len(SPEECH_BLOCKS)}"

# ориентировочный тайминг: 115 слов/мин + 2 с на смену слайда
_spoken_sec = {n: round(word_count(t) / 115 * 60) for n, t in SPEECH_BLOCKS.items()}
_slide_sec = {n: _spoken_sec[n] + 2 for n in SPEECH_BLOCKS}
_cum = 0
TIMING: dict[int, tuple[int, int, int]] = {}
for _n in range(1, TOTAL_SLIDES + 1):
    _start = _cum
    _cum += _slide_sec[_n]
    TIMING[_n] = (_spoken_sec[_n], _start, _cum)


def mmss(sec: int) -> str:
    return f"{sec // 60}:{sec % 60:02d}"


# ---------------------------------------------------------------- примитивы
def set_run_font(run, size, color, bold=False, italic=False, font=BODY):
    f = run.font
    f.name = font
    f.size = Pt(size)
    f.bold = bold
    f.italic = italic
    f.color.rgb = rgb(color)
    rPr = run._r.get_or_add_rPr()
    for tag in ("a:ea", "a:cs"):
        el = rPr.find(qn(tag))
        if el is None:
            el = etree.SubElement(rPr, qn(tag))
        el.set("typeface", font)


def set_bullet(par, color=ROSE, indent_in=0.24, char="•"):
    pPr = par._p.get_or_add_pPr()
    pPr.set("marL", str(int(Inches(indent_in))))
    pPr.set("indent", str(-int(Inches(indent_in))))
    buClr = etree.SubElement(pPr, qn("a:buClr"))
    srgb = etree.SubElement(buClr, qn("a:srgbClr"))
    srgb.set("val", color)
    buFont = etree.SubElement(pPr, qn("a:buFont"))
    buFont.set("typeface", "Arial")
    buChar = etree.SubElement(pPr, qn("a:buChar"))
    buChar.set("char", char)


def textbox(slide, x, y, w, h, anchor=MSO_ANCHOR.TOP):
    box = slide.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(h))
    tf = box.text_frame
    tf.word_wrap = True
    tf.auto_size = MSO_AUTO_SIZE.NONE
    tf.margin_left = tf.margin_right = tf.margin_top = tf.margin_bottom = 0
    tf.vertical_anchor = anchor
    return tf


def add_paras(tf, paras):
    """paras: список словарей: text | runs, size, color, bold, italic, font,
    align, before, after, spacing, bullet (цвет или None), indent."""
    first = True
    for spec in paras:
        p = tf.paragraphs[0] if first else tf.add_paragraph()
        first = False
        size = spec.get("size", 14)
        color = spec.get("color", INK)
        font = spec.get("font", BODY)
        bold = spec.get("bold", False)
        italic = spec.get("italic", False)
        runs = spec.get("runs")
        if runs is None:
            runs = [(spec.get("text", ""), {})]
        for text, ov in runs:
            r = p.add_run()
            r.text = text
            set_run_font(
                r,
                ov.get("size", size),
                ov.get("color", color),
                ov.get("bold", bold),
                ov.get("italic", italic),
                ov.get("font", font),
            )
        p.alignment = spec.get("align", PP_ALIGN.LEFT)
        if spec.get("before") is not None:
            p.space_before = Pt(spec["before"])
        if spec.get("after") is not None:
            p.space_after = Pt(spec["after"])
        if spec.get("spacing") is not None:
            p.line_spacing = spec["spacing"]
        if spec.get("bullet"):
            set_bullet(p, spec["bullet"] if isinstance(spec["bullet"], str) else ROSE,
                       spec.get("indent", 0.24))


def rect(slide, x, y, w, h, fill=None, line=None, line_w=0.75,
         shape=MSO_SHAPE.RECTANGLE, radius=None):
    sp = slide.shapes.add_shape(shape, Inches(x), Inches(y), Inches(w), Inches(h))
    if fill is None:
        sp.fill.background()
    else:
        sp.fill.solid()
        sp.fill.fore_color.rgb = rgb(fill)
    if line is None:
        sp.line.fill.background()
    else:
        sp.line.color.rgb = rgb(line)
        sp.line.width = Pt(line_w)
    try:
        sp.shadow.inherit = False
    except Exception:
        pass
    if radius is not None and shape == MSO_SHAPE.ROUNDED_RECTANGLE:
        try:
            sp.adjustments[0] = radius
        except Exception:
            pass
    tf = sp.text_frame
    tf.word_wrap = True
    tf.auto_size = MSO_AUTO_SIZE.NONE
    tf.margin_left = tf.margin_right = Inches(0.05)
    tf.margin_top = tf.margin_bottom = Inches(0.02)
    return sp


def shape_text(sp, paras, anchor=MSO_ANCHOR.MIDDLE):
    tf = sp.text_frame
    tf.vertical_anchor = anchor
    add_paras(tf, paras)


def label(slide, x, y, w, h, text, size=14, color=INK, bold=False, font=BODY,
          align=PP_ALIGN.LEFT, italic=False, spacing=None, anchor=MSO_ANCHOR.TOP):
    tf = textbox(slide, x, y, w, h, anchor)
    add_paras(tf, [dict(text=text, size=size, color=color, bold=bold, font=font,
                        align=align, italic=italic, spacing=spacing)])
    return tf


def footer(slide, idx):
    rect(slide, 0.65, 7.08, 12.03, 0.012, fill=SAND)
    label(slide, 0.65, 7.13, 8.0, 0.24,
          "Флора · система учёта цветочного магазина · курсовая работа, 2407г1",
          size=9, color=MUTED)
    label(slide, 11.2, 7.13, 1.48, 0.24, f"{idx:02d} / {TOTAL_SLIDES}",
          size=9, color=MUTED, align=PP_ALIGN.RIGHT)


def header(slide, idx, kicker, title):
    label(slide, 0.66, 0.42, 11.0, 0.28, kicker, size=11.5, color=ROSE, bold=True)
    title_size = fit_size(title, "georgia", 11.95, 29.5, 23.0)
    label(slide, 0.64, 0.7, 12.05, 0.68, title, size=title_size, color=INK, bold=True, font=HEAD)
    rect(slide, 0.67, 1.4, 0.58, 0.055, fill=GOLD)
    footer(slide, idx)


def add_picture(slide, name, x, y, w):
    path = IMG_DIR / name
    with Image.open(path) as im:
        aspect = im.height / im.width
    h = w * aspect
    pic = slide.shapes.add_picture(str(path), Inches(x), Inches(y), Inches(w), Inches(h))
    pic.line.color.rgb = rgb(SAND)
    pic.line.width = Pt(0.75)
    return h


NO_GRID = "{2D5ABB26-0587-4C30-8999-92F81FD0307C}"


def add_table(slide, x, y, col_widths, rows, header_h=0.5, row_h=0.62,
              size=12.5, header_size=12.5, header_fill=GREEN, header_color=CREAM,
              row_fills=(PAPER, "FBF8F1"), first_bold=False, first_color=None,
              first_font=None, aligns=None, valign=MSO_ANCHOR.MIDDLE):
    """rows[0] — заголовок; ячейка: str или dict(text, color, bold, font, size, align)."""
    nrows, ncols = len(rows), len(rows[0])
    total_w = sum(col_widths)
    total_h = header_h + row_h * (nrows - 1)
    gf = slide.shapes.add_table(nrows, ncols, Inches(x), Inches(y), Inches(total_w), Inches(total_h))
    table = gf.table
    tbl = gf._element.graphic.graphicData.tbl
    style = tbl.tblPr.find(qn("a:tableStyleId"))
    if style is None:
        style = etree.SubElement(tbl.tblPr, qn("a:tableStyleId"))
    style.text = NO_GRID
    for i, cw in enumerate(col_widths):
        table.columns[i].width = Inches(cw)
    for r in range(nrows):
        table.rows[r].height = Inches(header_h if r == 0 else row_h)
        for c in range(ncols):
            cell = table.cell(r, c)
            cell.margin_left = Inches(0.11)
            cell.margin_right = Inches(0.08)
            cell.margin_top = Inches(0.03)
            cell.margin_bottom = Inches(0.03)
            cell.vertical_anchor = valign
            raw = rows[r][c]
            spec = raw if isinstance(raw, dict) else {"text": str(raw)}
            cell.fill.solid()
            cell.fill.fore_color.rgb = rgb(header_fill if r == 0 else row_fills[(r - 1) % len(row_fills)])
            tf = cell.text_frame
            tf.word_wrap = True
            tf.paragraphs[0].text = ""
            p = tf.paragraphs[0]
            run = p.add_run()
            run.text = spec["text"]
            if r == 0:
                set_run_font(run, spec.get("size", header_size), spec.get("color", header_color),
                             True, False, spec.get("font", BODY))
                p.alignment = spec.get("align", PP_ALIGN.LEFT)
            else:
                color = spec.get("color", first_color if (c == 0 and first_color) else INK)
                font = spec.get("font", first_font if (c == 0 and first_font) else BODY)
                bold = spec.get("bold", first_bold if (c == 0 and first_bold) else False)
                set_run_font(run, spec.get("size", size), color, bold, False, font)
                if aligns:
                    p.alignment = spec.get("align", aligns[c])
            p.space_before = Pt(0)
            p.space_after = Pt(0)
            p.line_spacing = 0.98
    return table


# ---------------------------------------------------------------- слайды
def slide_01(s, idx):
    bg = s.background.fill
    bg.solid()
    bg.fore_color.rgb = rgb(GREEN)
    # декоративный круг и точка
    oval = rect(s, 9.3, 0.82, 3.75, 3.75, fill=DARK_OVAL, shape=MSO_SHAPE.OVAL)
    rect(s, 9.92, 1.02, 0.16, 0.16, fill=ROSE, shape=MSO_SHAPE.OVAL)
    label(s, 0.92, 0.78, 8.2, 0.3,
          "КУРСОВОЙ ПРОЕКТ · ДИСЦИПЛИНА «РАЗРАБОТКА ПРОГРАММНЫХ МОДУЛЕЙ»",
          size=11, color=GOLD_LIGHT, bold=True)
    label(s, 0.8, 1.3, 8.2, 1.65, "Флора", size=84, color="F8F2E4", bold=True, font=HEAD)
    rect(s, 0.92, 3.12, 1.15, 0.06, fill=GOLD)
    label(s, 0.9, 3.34, 8.3, 0.6, "Система учёта цветочного магазина", size=28, color="F8F2E4",
          bold=True)
    label(s, 0.92, 4.05, 8.2, 0.35,
          "сроки годности · остатки · букеты · заказы · отчёты · демо-режим",
          size=14.5, color=LIGHT)
    rect(s, 0.92, 5.28, 7.5, 0.018, fill=GREEN_LINE)
    label(s, 0.92, 5.48, 7.0, 0.26, "ВЫПОЛНИЛИ", size=10.5, color=GOLD_LIGHT, bold=True)
    label(s, 0.92, 5.74, 7.2, 0.72,
          "Горнева Александра Вячеславовна\nБезбородов Владислав Максимович",
          size=15.5, color="F8F2E4", spacing=1.18)
    label(s, 0.92, 6.56, 4.0, 0.3, "группа 2407г1", size=12.5, color=LIGHT)
    label(s, 8.55, 5.48, 4.1, 0.26, "РУКОВОДИТЕЛЬ", size=10.5, color=GOLD_LIGHT, bold=True)
    label(s, 8.55, 5.74, 4.25, 0.4, "Банников Владислав Сергеевич", size=15.5, color="F8F2E4")
    label(s, 8.55, 6.56, 4.0, 0.3, "2026", size=12.5, color=LIGHT)
    tf = textbox(s, 9.55, 2.02, 3.25, 1.4, MSO_ANCHOR.MIDDLE)
    add_paras(tf, [
        dict(text="C# · .NET 8 · WPF", size=13.5, color="F8F2E4", bold=True, align=PP_ALIGN.CENTER, after=3),
        dict(text="MVVM · SQLite · EF Core", size=13.5, color="F8F2E4", bold=True, align=PP_ALIGN.CENTER, after=10),
        dict(text="запуск: Flora.exe --demo", size=11, color=LIGHT, align=PP_ALIGN.CENTER, font=MONO),
    ])


def slide_02(s, idx):
    header(s, idx, "01 · ПРОБЛЕМА", "Цветок живёт дни — тетрадь этого не видит")
    tf = textbox(s, 0.68, 1.78, 7.0, 4.6)
    add_paras(tf, [
        dict(runs=[("Роза живёт 7 дней, тюльпан — 3–4. ", {"bold": True}),
                   ("У каждой партии свой срок годности и своя цена, даже если цветок называется одинаково.", {})],
             size=18.5, color=INK, after=16, spacing=1.1, bullet=True),
        dict(runs=[("Тетрадь отвечает «сколько лежит», ", {"bold": True}),
                   ("но не подскажет, что завянет завтра и что пора уценить.", {})],
             size=18.5, color=INK, after=16, spacing=1.1, bullet=True),
        dict(runs=[("Букет собирается только из того, что реально есть на складе, ", {"bold": True}),
                   ("и его цена зависит от срока партий.", {})],
             size=18.5, color=INK, after=16, spacing=1.1, bullet=True),
        dict(runs=[("Заказ живёт своей жизнью: ", {"bold": True}),
                   ("срок готовности, доставка, списание состава, отмена — всё это нужно помнить.", {})],
             size=18.5, color=INK, after=0, spacing=1.1, bullet=True),
    ])
    card = rect(s, 7.98, 1.68, 4.7, 4.98, fill=GREEN, shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.055)
    label(s, 8.3, 1.96, 4.1, 0.28, "ВОПРОСЫ, НА КОТОРЫЕ ОТВЕЧАЕТ «ФЛОРА»", size=10.5,
          color=GOLD_LIGHT, bold=True)
    qs = ["Что завянет на этой неделе?", "Что пора уценить?", "Можно ли собрать букет из остатков?",
          "Сколько он стоит и не просрочен ли заказ?"]
    yy = 2.5
    for i, q in enumerate(qs):
        label(s, 8.3, yy, 0.55, 0.4, f"0{i + 1}", size=17, color=GOLD_LIGHT, bold=True, font=HEAD)
        label(s, 8.9, yy + 0.02, 3.55, 0.62, q, size=16.5, color="F8F2E4", spacing=1.02)
        yy += 0.78
    rect(s, 8.3, 5.72, 4.06, 0.015, fill=GREEN_LINE)
    label(s, 8.3, 5.88, 4.1, 0.62,
          "«Флора» видит разницу между партиями и отвечает на эти вопросы каждый день.",
          size=12.5, color=LIGHT, italic=True, spacing=1.08)


def slide_03(s, idx):
    header(s, idx, "02 · ПРОЕКТ", "Одно окно вместо тетради и трёх таблиц")
    chips = ["Поставщик", "Партия", "Остаток", "Букет", "Заказ", "Отчёт"]
    cw, gap, ch = 1.74, 0.28, 0.48
    x = 0.66
    for i, c in enumerate(chips):
        last = i == len(chips) - 1
        sp = rect(s, x, 1.62, cw, ch, fill=(ROSE if last else PALE),
                  shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.22)
        shape_text(sp, [dict(text=c, size=12.5, color=("F8F2E4" if last else GREEN), bold=True,
                             align=PP_ALIGN.CENTER)])
        x += cw
        if not last:
            ar = rect(s, x + 0.055, 1.62 + ch / 2 - 0.085, gap - 0.11, 0.17, fill=GOLD,
                      shape=MSO_SHAPE.RIGHT_ARROW)
            x += gap
    cards = [
        ("Справочники", "Цветы, поставщики, упаковка, клиенты. Удалить используемое нельзя — отказ с причиной."),
        ("Поступления", "Партии с датой «годен до», остатком и закупочной ценой. Ручное списание с причиной."),
        ("Сроки и уценка", "Дни до завядания, четыре статуса, скидка по порогам. Панель сроков на главном экране."),
        ("Букеты", "Готовые с каталожной ценой и «в сборке»: цена считается по остаткам с уценкой."),
        ("Конструктор", "Сборка из остатков: лимит по цветку, цена с уценкой до сохранения. «Оформить заказ»."),
        ("Заказы и доставка", "Клиент, срок, статус, адрес и стоимость. Списание состава при «готов», возврат при отмене."),
        ("Отчёты", "Сроки и уценка, остатки по закупке и продаже, продажи за период и средний чек."),
        ("Настройки", "Пороги 3 / 2 / 20 %, «По умолчанию», полное удаление данных с подтверждением."),
    ]
    cwid, cgap, chei = 2.86, 0.196, 1.78
    for i, (h, b) in enumerate(cards):
        col, row = i % 4, i // 4
        cx = 0.65 + col * (cwid + cgap)
        cy = 2.34 + row * (chei + 0.17)
        rect(s, cx, cy, cwid, chei, fill=PAPER, line=SAND, line_w=0.75,
             shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.06)
        rect(s, cx + 0.2, cy + 0.22, 0.3, 0.045, fill=(ROSE if i % 2 == 0 else GOLD))
        label(s, cx + 0.2, cy + 0.33, cwid - 0.4, 0.34, h, size=16, color=GREEN, bold=True, font=HEAD)
        label(s, cx + 0.2, cy + 0.73, cwid - 0.4, 0.98, b, size=12, color=INK, spacing=1.05)
    label(s, 0.66, 6.52, 12.0, 0.3,
          "11 окон  ·  11 таблиц  ·  7 расчётных классов  ·  987 автотестов  ·  демо-режим --demo",
          size=13, color=GREEN2, bold=True)


def slide_04(s, idx):
    header(s, idx, "03 · КАК ЭТО РАБОТАЕТ", "Одна роза — четыре разные судьбы")
    label(s, 0.68, 1.55, 12.0, 0.32,
          "Роза: 150,00 ₽, срок 7 дней. Пороги по умолчанию: предупреждение — 3 дня, уценка — 2 дня, скидка — 20 %.",
          size=14, color=MUTED)
    rows = [
        ["Поступила", "Годен до", "Дней осталось", "Статус", "Цена продажи"],
        ["16.12.2026", "22.12.2026", "5", {"text": "свежий", "color": GREEN2, "bold": True}, "150,00 ₽"],
        ["14.12.2026", "20.12.2026", "3", {"text": "скоро завянет", "color": GOLD_DARK, "bold": True}, "150,00 ₽"],
        ["13.12.2026", "19.12.2026", "2", {"text": "уценка 20 %", "color": ROSE, "bold": True},
         {"text": "120,00 ₽", "color": ROSE, "bold": True}],
        ["09.12.2026", "15.12.2026", "−2", {"text": "завял", "color": MUTED, "bold": True},
         {"text": "— (0,00 ₽)", "color": MUTED}],
    ]
    add_table(s, 0.68, 2.08, [1.78, 1.68, 1.55, 2.45, 1.74], rows, header_h=0.52, row_h=0.64,
              size=14.5, header_size=12.5, header_fill=GREEN, header_color="F8F2E4",
              aligns=[PP_ALIGN.LEFT, PP_ALIGN.LEFT, PP_ALIGN.CENTER, PP_ALIGN.LEFT, PP_ALIGN.LEFT],
              first_bold=False)
    # правая карточка «почему так»
    rect(s, 10.06, 2.08, 2.62, 3.16, fill=GREEN, shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.06)
    label(s, 10.28, 2.26, 2.2, 0.26, "ПОЧЕМУ ТАК", size=10.5, color=GOLD_LIGHT, bold=True)
    label(s, 10.28, 2.6, 2.2, 2.45,
          "День поступления входит в срок. Дата «годен до» фиксируется при оприходовании и не меняется при правке справочника.\n\nУценённая партия одновременно «скоро завянет» — предупреждение остаётся.",
          size=11.5, color="F8F2E4", spacing=1.08)
    # формулы
    pills = ["Годен до = поступление + (срок − 1)",
             "Дней осталось = годен до − сегодня + 1",
             "Приоритет: завял → уценка → скоро завянет → свежий"]
    px, pw, pgap = 0.68, 3.88, 0.155
    for p in pills:
        sp = rect(s, px, 5.5, pw, 0.62, fill=PALE, shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.12)
        shape_text(sp, [dict(text=p, size=12, color=INK, bold=True, align=PP_ALIGN.CENTER)])
        px += pw + pgap
    label(s, 0.68, 6.34, 12.0, 0.3,
          "Пример на 18.12.2026. Всё считается от текущей даты из IClock — в тестах это фиксированный день.",
          size=11.5, color=MUTED, italic=True)


def slide_05(s, idx):
    header(s, idx, "04 · АРХИТЕКТУРА", "Ядро не знает про WPF. Интерфейс — про SQL")
    # Flora.App
    rect(s, 0.65, 1.62, 7.75, 2.0, fill=PAPER, line=GREEN2, line_w=1.25,
         shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.05)
    label(s, 0.9, 1.76, 7.2, 0.32, "Flora.App · WPF · net8.0-windows", size=15.5, color=GREEN, bold=True, font=HEAD)
    app_boxes = [
        ("Окна (XAML)", "11 окон: главное и 10 диалогов. Только разметка и привязки {Binding}."),
        ("Presentation", "ViewModelBase, RelayCommand, 11 моделей, MoneyText, IDialogService. Без WPF и EF."),
        ("WpfDialogService · DI", "Реализация диалогов и MessageBox. Сборка зависимостей — App.xaml.cs."),
    ]
    for i, (h, b) in enumerate(app_boxes):
        bx = 0.9 + i * (2.31 + 0.16)
        rect(s, bx, 2.2, 2.31, 1.24, fill=SUB_CARD, line=SAND, line_w=0.6,
             shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.07)
        label(s, bx + 0.14, 2.3, 2.05, 0.3, h, size=12.5, color=GREEN2, bold=True)
        label(s, bx + 0.14, 2.6, 2.05, 0.8, b, size=10.5, color=INK, spacing=1.03)
    # стрелка
    rect(s, 0.98, 3.72, 0.42, 0.4, fill=GOLD, shape=MSO_SHAPE.DOWN_ARROW)
    label(s, 1.56, 3.8, 6.95, 0.28,
          "Одна зависимость: App → Core. Обратной нет — проверяет архитектурный тест.",
          size=11, color=MUTED)
    # Flora.Core
    rect(s, 0.65, 4.2, 7.75, 2.2, fill=PAPER, line=GREEN, line_w=1.5,
         shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.05)
    label(s, 0.9, 4.32, 7.2, 0.32, "Flora.Core · net8.0 · без WPF", size=15.5, color=GREEN, bold=True, font=HEAD)
    core_boxes = [
        ("Domain", "11 сущностей и перечисления: BouquetKind, OrderStatus, ShelfStatus."),
        ("Engines", "7 классов расчётов: статические функции без состояния и без часов."),
        ("Data", "FloraDbContext, репозитории, 5 миграций EF Core, DemoDataSeeder."),
        ("Storage · Time", "AppPaths: flora.db и flora.demo.db. IClock → SystemClock."),
    ]
    cw4 = (7.25 - 3 * 0.14) / 4
    for i, (h, b) in enumerate(core_boxes):
        bx = 0.9 + i * (cw4 + 0.14)
        rect(s, bx, 4.78, cw4, 1.48, fill=SUB_CARD, line=SAND, line_w=0.6,
             shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.07)
        label(s, bx + 0.13, 4.89, cw4 - 0.24, 0.28, h, size=12.5, color=GREEN2, bold=True)
        label(s, bx + 0.13, 5.2, cw4 - 0.24, 1.0, b, size=10.5, color=INK, spacing=1.04)
    label(s, 0.66, 6.52, 12.0, 0.3,
          "Хранилище: SQLite, %LOCALAPPDATA%\\Flora\\flora.db (+ WAL)   ·   тесты: Flora.Core.Tests и Flora.App.Tests",
          size=11.5, color=MUTED)
    # правая карточка: поток данных
    rect(s, 8.72, 1.62, 3.98, 4.78, fill=GREEN, shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.05)
    label(s, 8.98, 1.85, 3.45, 0.26, "ПОТОК ДАННЫХ", size=10.5, color=GOLD_LIGHT, bold=True)
    tf = textbox(s, 8.98, 2.18, 3.46, 1.0)
    add_paras(tf, [dict(runs=[("XAML → {Binding} → ViewModel → IRepository → EF Core → SQLite", {})],
                        size=14, color="F8F2E4", bold=True, spacing=1.08)])
    rect(s, 8.98, 3.28, 3.45, 0.015, fill=GREEN_LINE)
    tf = textbox(s, 8.98, 3.46, 3.48, 2.75)
    add_paras(tf, [
        dict(text="ViewModel не знает про WPF: только свойства и команды.", size=12.5, color=LIGHT,
             after=9, spacing=1.08, bullet=GOLD_LIGHT, indent=0.2),
        dict(text="Репозитории и диалоги — интерфейсы; в тестах вместо них фейки.", size=12.5, color=LIGHT,
             after=9, spacing=1.08, bullet=GOLD_LIGHT, indent=0.2),
        dict(text="Дата приходит из IClock, а не из системных часов — движки детерминированы.", size=12.5,
             color=LIGHT, after=9, spacing=1.08, bullet=GOLD_LIGHT, indent=0.2),
        dict(text="Одна операция репозитория — один короткий контекст EF Core.", size=12.5, color=LIGHT,
             after=0, spacing=1.08, bullet=GOLD_LIGHT, indent=0.2),
    ])


def slide_06(s, idx):
    header(s, idx, "05 · МОДЕЛЬ ДАННЫХ", "11 таблиц, 3НФ и ограничения на уровне схемы")
    rows = [
        ["Группа", "Таблицы", "Что важно"],
        [{"text": "Справочники", "bold": True, "color": GREEN}, {"text": "suppliers, flowers, packaging, clients", "font": MONO, "size": 11.5},
         "Уникальные имена; удалить используемое нельзя"],
        [{"text": "Склад", "bold": True, "color": GREEN}, {"text": "flower_batches, batch_write_offs", "font": MONO, "size": 11.5},
         "CHECK: 0 ≤ remaining ≤ quantity; списание с причиной"],
        [{"text": "Букеты", "bold": True, "color": GREEN}, {"text": "bouquets, bouquet_items", "font": MONO, "size": 11.5},
         "kind: ready / custom; цена NULL или ≥ 0"],
        [{"text": "Заказы", "bold": True, "color": GREEN}, {"text": "orders, order_stock_uses", "font": MONO, "size": 11.5},
         "Статус из пяти; total_kopecks ≥ 0; доставка ≥ 0"],
        [{"text": "Настройки", "bold": True, "color": GREEN}, {"text": "settings", "font": MONO, "size": 11.5},
         "warning_days, discount_days, discount_percent"],
    ]
    add_table(s, 0.65, 1.62, [1.5, 3.25, 3.3], rows, header_h=0.46, row_h=0.7,
              size=12, header_size=12, first_bold=False)
    tf = textbox(s, 0.66, 5.72, 8.0, 0.95)
    add_paras(tf, [
        dict(runs=[("Деньги", {"bold": True, "color": GREEN2}), (" — целые копейки (long / INTEGER), рубли только на выводе.  ", {}),
                   ("Даты", {"bold": True, "color": GREEN2}), (" — DateOnly, в базе текст ГГГГ-ММ-ДД.", {})],
             size=12.5, color=INK, after=4, spacing=1.05),
        dict(runs=[("Перечисления", {"bold": True, "color": GREEN2}), (" — текст (ready / custom, new / in_progress / …) с CHECK в схеме: база читается глазами.", {})],
             size=12.5, color=INK, spacing=1.05),
    ])
    rect(s, 8.92, 1.62, 3.78, 3.9, fill=GREEN, shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.055)
    label(s, 9.17, 1.84, 3.3, 0.26, "ОГРАНИЧЕНИЯ СХЕМЫ", size=10.5, color=GOLD_LIGHT, bold=True)
    tf = textbox(s, 9.17, 2.2, 3.3, 3.2)
    add_paras(tf, [
        dict(runs=[("CHECK: ", {"bold": True}), ("цены ≥ 0, количество > 0, остаток ≤ поступившего, total ≥ 0, статусы из списка.", {})],
             size=11.5, color=LIGHT, after=7, spacing=1.05, bullet=GOLD_LIGHT, indent=0.18),
        dict(runs=[("UNIQUE: ", {"bold": True}), ("имена цветов, поставщиков, упаковки.", {})],
             size=11.5, color=LIGHT, after=7, spacing=1.05, bullet=GOLD_LIGHT, indent=0.18),
        dict(runs=[("FK: ", {"bold": True}), ("RESTRICT на историю, CASCADE на зависимые строки.", {})],
             size=11.5, color=LIGHT, after=7, spacing=1.05, bullet=GOLD_LIGHT, indent=0.18),
        dict(runs=[("WAL: ", {"bold": True}), ("целостность базы при сбое питания.", {})],
             size=11.5, color=LIGHT, after=0, spacing=1.05, bullet=GOLD_LIGHT, indent=0.18),
    ])
    rect(s, 8.92, 5.62, 3.78, 1.15, fill=PALE, shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.08)
    label(s, 9.14, 5.72, 3.4, 0.26, "Пять миграций EF Core", size=12, color=GREEN, bold=True)
    label(s, 9.14, 5.99, 3.4, 0.72,
          "InitialCreate · AddRemainingNotAboveQuantity · AddBatchWriteOffs · AddOrderStockUses · AddOrderTotal",
          size=9.5, color=INK, font=MONO, spacing=1.05)


def slide_07(s, idx):
    header(s, idx, "06 · РАСЧЁТНОЕ ЯДРО", "Семь классов, в которых живут все правила")
    rows = [
        ["Класс", "Что решает", "Правило"],
        [{"text": "ShelfLifeEngine", "font": MONO, "bold": True, "color": GREEN, "size": 11.5}, "Сроки",
         "«Годен до» = поступление + (срок − 1).  Дней осталось = «годен до» − сегодня + 1."],
        [{"text": "DiscountEngine · ShelfPolicy", "font": MONO, "bold": True, "color": GREEN, "size": 11.5}, "Статус и скидка",
         "Приоритет: завял → уценка P % → скоро завянет → свежий.  Цена: round(цена × (100 − P) / 100), половина копейки вверх.  Пороги 3 / 2 / 20 (0–60 / 0–60 / 0–90)."],
        [{"text": "BouquetPriceEngine", "font": MONO, "bold": True, "color": GREEN, "size": 11.5}, "Цена букета",
         "Готовый — по составу из цен справочника.  «В сборке» — FEFO: партии с остатком и не завядшие, с уценкой; не хватает остатка — null («—»)."],
        [{"text": "OrderEngine", "font": MONO, "bold": True, "color": GREEN, "size": 11.5}, "Заказ",
         "Цепочка: новый → в сборке → готов → доставлен; отмена из первых трёх.  Просрочен — «новый» или «в сборке» со сроком раньше сегодня.  Сумма = букет + доставка."],
        [{"text": "ReportEngine", "font": MONO, "bold": True, "color": GREEN, "size": 11.5}, "Отчёты",
         "Сроки: завядшие — 0, итог по цене со скидкой.  Остатки: закупка и продажа без уценки.  Продажи: «доставлен» за период, средний чек."],
        [{"text": "MoneyParser", "font": MONO, "bold": True, "color": GREEN, "size": 11.5}, "Ввод сумм",
         "«2 500,00» → 250 000 коп.; «2500» → 250 000.  Пробелы — только разделители тысяч; мусор и минус отклоняются."],
    ]
    add_table(s, 0.65, 1.62, [2.55, 1.55, 7.93], rows, header_h=0.42, row_h=0.65,
              size=11, header_size=11.5, valign=MSO_ANCHOR.MIDDLE)
    rect(s, 0.66, 6.12, 0.05, 0.42, fill=ROSE)
    label(s, 0.84, 6.12, 11.7, 0.52,
          "Движки — статические чистые функции: даты, данные и политика приходят аргументами; DateTime.Now внутри запрещён — это проверяет архитектурный тест. Presentation не считает скидки и средние чеки сам.",
          size=11.5, color=INK, spacing=1.06)


def slide_08(s, idx):
    header(s, idx, "07 · ПОЧЕМУ ТАК", "Четыре решения, которые делают учёт честным")
    cards = [
        ("01", "Сумма заказа фиксируется в заказе",
         "Цена сборки меняется со дня на день, а договорная сумма — нет. orders.total_kopecks пишется при оформлении и правке заказа; отчёт продаж и список заказов не зависят от будущих цен и остатков. Миграция AddOrderTotal."),
        ("02", "«Готов» списывает, отмена возвращает",
         "При переводе в «готов» партии расходуются по FEFO, расход пишется построчно в order_stock_uses. Отмена из «готов» возвращает то же на те же партии. Статус, остатки и расход меняются одним SaveChanges."),
        ("03", "Завядшее не продаётся",
         "В отчёте по срокам у завядшей партии цена «—» и 0,00 ₽; в конструкторе и в списании состава она не участвует. В отчёте по остаткам остаётся как физический остаток — по учётным ценам без уценки."),
        ("04", "Удаление данных — одна транзакция",
         "ResetAll очищает все 11 таблиц, включая настройки, запросами EF Core в одной транзакции. Схема и журнал миграций остаются — база сразу рабочая. В демо-режиме магазин заполнится заново при следующем запуске."),
    ]
    w, h = 5.94, 2.2
    for i, (num, head, body) in enumerate(cards):
        col, row = i % 2, i // 2
        cx, cy = 0.65 + col * (w + 0.15), 1.62 + row * (h + 0.16)
        rect(s, cx, cy, w, h, fill=PAPER, line=SAND, line_w=0.75,
             shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.055)
        label(s, cx + 0.26, cy + 0.19, 0.6, 0.36, num, size=17, color=GOLD, bold=True, font=HEAD)
        head_size = fit_size(head, "georgia", w - 1.2, 17.5, 14.5)
        label(s, cx + 0.86, cy + 0.17, w - 1.12, 0.4, head, size=head_size, color=GREEN, bold=True, font=HEAD)
        label(s, cx + 0.3, cy + 0.76, w - 0.56, 1.3, body, size=13, color=INK, spacing=1.08)


def slide_09(s, idx):
    header(s, idx, "08 · ИНТЕРФЕЙС", "11 окон: главное и 10 диалогов")
    h = add_picture(s, "main-window.png", 0.62, 1.56, 7.75)
    label(s, 0.64, 1.56 + h + 0.11, 7.75, 0.42,
          "Flora.exe --demo, 18.12.2026: каталог букетов и панель сроков. Сводка: «Скоро завянут: 2, уценены: 2, завяли: 1».",
          size=10.5, color=MUTED, italic=True, spacing=1.05)
    tf = textbox(s, 8.65, 1.56, 4.05, 5.3)
    add_paras(tf, [
        dict(text="Главное окно — рабочее место продавца:", size=13.5, color=INK, bold=True, after=6),
        dict(runs=[("Каталог: ", {"bold": True, "color": GREEN}),
                   ("готовые букеты с ценой и «в сборке» — цена по остаткам (710,00 ₽).", {})],
             size=12.5, color=INK, after=5, spacing=1.05, bullet=ROSE, indent=0.2),
        dict(runs=[("Панель сроков: ", {"bold": True, "color": GREEN}),
                   ("9 партий с остатком: дни, статус, цена; сверху срочные.", {})],
             size=12.5, color=INK, after=5, spacing=1.05, bullet=ROSE, indent=0.2),
        dict(runs=[("Строка состояния: ", {"bold": True, "color": GREEN}),
                   ("«Букетов: 4, партий с остатком: 9» и путь к базе — видно, что режим демо.", {})],
             size=12.5, color=INK, after=12, spacing=1.05, bullet=ROSE, indent=0.2),
        dict(text="Остальные десять окон:", size=13.5, color=INK, bold=True, after=6),
        dict(runs=[("Справочники  ", {"bold": True, "color": GREEN2}), ("Цветы · Поставщики · Упаковка · Клиенты", {})],
             size=12, color=INK, after=5, spacing=1.03),
        dict(runs=[("Склад  ", {"bold": True, "color": GREEN2}), ("Поступления", {})],
             size=12, color=INK, after=5, spacing=1.03),
        dict(runs=[("Букеты  ", {"bold": True, "color": GREEN2}), ("Букеты · Конструктор", {})],
             size=12, color=INK, after=5, spacing=1.03),
        dict(runs=[("Продажи  ", {"bold": True, "color": GREEN2}), ("Заказы · Отчёты", {})],
             size=12, color=INK, after=5, spacing=1.03),
        dict(runs=[("Система  ", {"bold": True, "color": GREEN2}), ("Настройки", {})],
             size=12, color=INK, after=0, spacing=1.03),
    ])


def slide_10(s, idx):
    header(s, idx, "09 · КОНСТРУКТОР", "Букет из того, что реально есть на складе")
    h = add_picture(s, "builder.png", 0.62, 1.5, 6.3)
    label(s, 0.64, 1.5 + h + 0.08, 6.3, 0.5,
          "Собрано вживую 18.12.2026: 2 герберы × 70,00 + 3 розы × 150,00 + «Крафт» 120,00 = 710,00 ₽.",
          size=10.5, color=MUTED, italic=True, spacing=1.05)
    tf = textbox(s, 7.22, 1.5, 5.46, 5.4)
    add_paras(tf, [
        dict(runs=[("Предложения склада ", {"bold": True, "color": GREEN}),
                   ("— только партии с остатком и не завядшие: срок, статус, цена штуки с уценкой (тюльпан 72,00 ₽, лилия 144,00 ₽).", {})],
             size=13.5, color=INK, after=8, spacing=1.06, bullet=ROSE, indent=0.2),
        dict(runs=[("Лимит ", {"bold": True, "color": GREEN}),
                   ("— количество не больше суммарного остатка цветка (роза — 30 шт.); повтор цветка в составе запрещён.", {})],
             size=13.5, color=INK, after=8, spacing=1.06, bullet=ROSE, indent=0.2),
        dict(runs=[("Цена до сохранения: ", {"bold": True, "color": GREEN}),
                   ("«Цветы: 590,00 ₽ · упаковка: 120,00 ₽ · итог: 710,00 ₽».", {})],
             size=13.5, color=INK, after=8, spacing=1.06, bullet=ROSE, indent=0.2),
        dict(runs=[("FEFO: ", {"bold": True, "color": GREEN}),
                   ("сначала истекающие партии; не хватило остатка — букет не собирается, цена «—».", {})],
             size=13.5, color=INK, after=8, spacing=1.06, bullet=ROSE, indent=0.2),
        dict(runs=[("Сохранить как «в сборке» ", {"bold": True, "color": GREEN}),
                   ("— букет custom с ценой NULL: цена считается заново. ", {}),
                   ("«Оформить заказ» ", {"bold": True, "color": GREEN}),
                   ("— заказ «новый» с зафиксированной суммой.", {})],
             size=13.5, color=INK, after=8, spacing=1.06, bullet=ROSE, indent=0.2),
        dict(runs=[("Проверка на ошибках: ", {"bold": True, "color": GREEN}),
                   ("дубль отвечает «Цветок «Гербера» уже есть в составе…», количество больше остатка отклоняется.", {})],
             size=13.5, color=INK, after=0, spacing=1.06, bullet=ROSE, indent=0.2),
    ])


def slide_11(s, idx):
    header(s, idx, "10 · ОТЧЁТЫ И ЗАКАЗЫ", "Отчёты и заказы: цифры сходятся")
    h1 = add_picture(s, "reports-shelf.png", 0.5, 1.52, 6.08)
    add_picture(s, "orders.png", 6.76, 1.52, 6.08)
    label(s, 0.52, 1.52 + h1 + 0.09, 6.0, 0.44,
          "Отчёт по срокам: 9 строк с остатком, итог по цене со скидкой — 13 678,00 ₽.",
          size=10.5, color=MUTED, italic=True, spacing=1.03)
    label(s, 6.78, 1.52 + h1 + 0.09, 6.0, 0.44,
          "Заказы: 6 во всех пяти статусах; один просрочен. Суммы зафиксированы при оформлении.",
          size=10.5, color=MUTED, italic=True, spacing=1.03)
    bar = rect(s, 0.5, 6.05, 12.33, 0.78, fill=PALE, shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.12)
    shape_text(bar, [dict(
        text="Остатки: закупка 8 725,00 ₽ · продажа 14 560,00 ₽   ·   Продажи за декабрь: 1 заказ, 2 850,00 ₽, средний чек 2 850,00 ₽   ·   «В сборке»: 710,00 + доставка 400,00 = 1 110,00 ₽",
        size=11.5, color=GREEN, bold=True, align=PP_ALIGN.CENTER, spacing=1.05)])


def slide_12(s, idx):
    header(s, idx, "11 · ПРОВЕРЕНО", "987 автотестов — и ни одного падения")
    stats = [
        ("987", "автотестов: 573 Core + 414 App"),
        ("613 + 374", "контрактные тесты независимого ассистента (шаги 1–10) и собственные"),
        ("0 / 0", "ошибок и предупреждений: сборка Debug и Release"),
    ]
    xs, ws = [0.65, 4.78, 8.91], [3.95, 3.95, 3.77]
    for (num, cap), x, w in zip(stats, xs, ws):
        rect(s, x, 1.58, w, 1.42, fill=PAPER, line=SAND, line_w=0.75,
             shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.07)
        label(s, x + 0.26, 1.68, w - 0.5, 0.72, num, size=34, color=ROSE, bold=True, font=HEAD)
        label(s, x + 0.26, 2.42, w - 0.46, 0.46, cap, size=10.5, color=MUTED, spacing=1.02)
    tf = textbox(s, 0.68, 3.22, 12.0, 2.7)
    add_paras(tf, [
        dict(runs=[("Три уровня: ", {"bold": True, "color": GREEN}),
                   ("движки (чистые функции) · хранилище (реальная SQLite: репозитории, миграции, CHECK, транзакции) · представление (ViewModels на фейках, IClock).", {})],
             size=13.5, color=INK, after=8, spacing=1.06, bullet=ROSE, indent=0.22),
        dict(runs=[("Архитектурные тесты: ", {"bold": True, "color": GREEN}),
                   ("Core без WPF, движки без DateTime.Now, Presentation без своей арифметики и MessageBox, все {Binding} существуют.", {})],
             size=13.5, color=INK, after=8, spacing=1.06, bullet=ROSE, indent=0.22),
        dict(runs=[("Тесты нашли реальные дефекты: ", {"bold": True, "color": GREEN}),
                   ("остаток больше поступившего; Order.Update перезаписывал чужие правки; MoneyText падал на long.MinValue; MoneyParser принимал «1 2 3» за 123.", {})],
             size=13.5, color=INK, after=8, spacing=1.06, bullet=ROSE, indent=0.22),
        dict(runs=[("Чистая копия репозитория: ", {"bold": True, "color": GREEN}),
                   ("сборка 0/0 и те же 987. Публикация: 27 файлов, 7,9 МБ (framework-dependent) или 265 файлов, 152,3 МБ (self-contained).", {})],
             size=13.5, color=INK, after=0, spacing=1.06, bullet=ROSE, indent=0.22),
    ])
    bar = rect(s, 0.65, 6.08, 12.03, 0.6, fill=PALE, shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.14)
    shape_text(bar, [dict(
        text="Проверено вживую 18.12.2026: запуск --demo, конструктор (710,00 ₽), отчёты (13 678,00 ₽), заказы, настройки.",
        size=12, color=GREEN, bold=True, align=PP_ALIGN.CENTER)])


def slide_13(s, idx):
    header(s, idx, "12 · ИТОГИ", "Что получилось")
    tf = textbox(s, 0.68, 1.66, 7.2, 3.5)
    add_paras(tf, [
        dict(text="Рабочее настольное приложение: от поступления цветка до отчёта о продажах.", size=15.5,
             color=INK, after=11, spacing=1.07, bullet=ROSE, indent=0.24),
        dict(text="11 таблиц, 5 миграций, 11 окон, 7 расчётных классов, 12 коммитов по шагам.", size=15.5,
             color=INK, after=11, spacing=1.07, bullet=ROSE, indent=0.24),
        dict(text="987 автотестов; сборка без ошибок и предупреждений; публикация одним каталогом.", size=15.5,
             color=INK, after=11, spacing=1.07, bullet=ROSE, indent=0.24),
        dict(text="Демо-режим --demo: магазин на текущую дату в отдельной базе, без дублей при повторном запуске.", size=15.5,
             color=INK, after=11, spacing=1.07, bullet=ROSE, indent=0.24),
        dict(text="Документация: ТЗ, спецификации, пояснительная записка, журнал этапов, чек-лист приёмки.", size=15.5,
             color=INK, after=0, spacing=1.07, bullet=ROSE, indent=0.24),
    ])
    label(s, 0.68, 5.22, 7.1, 0.8,
          "Осознанно вне рамок: сеть и синхронизация, многопользовательский режим, онлайн-оплата, учёт сотрудников, смен и налогов.",
          size=12, color=MUTED, italic=True, spacing=1.08)
    rect(s, 8.15, 1.62, 4.53, 4.9, fill=GREEN, shape=MSO_SHAPE.ROUNDED_RECTANGLE, radius=0.05)
    label(s, 8.45, 1.9, 3.9, 0.26, "РЕПОЗИТОРИЙ", size=10.5, color=GOLD_LIGHT, bold=True)
    tf_url = textbox(s, 8.45, 2.16, 3.95, 0.66)
    add_paras(tf_url, [dict(text="github.com/\naleksandragorneva28185-glitch/flora", size=12.5, color="F8F2E4",
                            bold=True, spacing=1.12)])
    label(s, 8.45, 2.98, 3.9, 0.26, "ЗАПУСК", size=10.5, color=GOLD_LIGHT, bold=True)
    label(s, 8.45, 3.23, 3.9, 0.34, "Flora.exe --demo", size=15, color="F8F2E4", bold=True, font=MONO)
    rect(s, 8.45, 3.8, 3.9, 0.015, fill=GREEN_LINE)
    label(s, 8.45, 4.04, 3.95, 0.9, "Спасибо за внимание!", size=26, color="F8F2E4", bold=True, font=HEAD)
    label(s, 8.45, 4.98, 3.95, 0.34, "Готовы ответить на вопросы.", size=13, color=LIGHT)
    label(s, 8.45, 5.86, 3.95, 0.3, "Горнева А. В. · Безбородов В. М. · 2407г1", size=10.5, color=LIGHT)


BUILDERS = [slide_01, slide_02, slide_03, slide_04, slide_05, slide_06, slide_07, slide_08,
            slide_09, slide_10, slide_11, slide_12, slide_13]


# ---------------------------------------------------------------- сборка
def build():
    prs = Presentation()
    prs.slide_width = Inches(SW)
    prs.slide_height = Inches(SH)
    blank = prs.slide_layouts[6]
    for i, builder in enumerate(BUILDERS, start=1):
        slide = prs.slides.add_slide(blank)
        builder(slide, i)
        spoken, start, end = TIMING[i]
        notes = (
            f"СЛАЙД {i} · речь ≈ {spoken} с · ориентир {mmss(start)}–{mmss(end)}\n"
            f"(речь дословно — docs/report/doklad.md; в темпе 115 слов/мин плюс пауза на смену слайда)\n\n"
            + SPEECH_BLOCKS[i]
        )
        slide.notes_slide.notes_text_frame.text = notes
    OUT.parent.mkdir(parents=True, exist_ok=True)
    prs.save(str(OUT))
    return prs


def report(prs):
    total_words = sum(word_count(t) for t in SPEECH_BLOCKS.values())
    print(f"Файл: {OUT}  ({OUT.stat().st_size} байт), слайдов: {len(prs.slides)}")
    print(f"Слов в речи: {total_words}; чистое чтение ≈ {mmss(round(total_words / 115 * 60))} (115 слов/мин)")
    for n in range(1, TOTAL_SLIDES + 1):
        spoken, start, end = TIMING[n]
        print(f"  слайд {n:2d}: {word_count(SPEECH_BLOCKS[n]):3d} слов, ≈{spoken:2d} с  ->  {mmss(start)}–{mmss(end)}")


if __name__ == "__main__":
    prs = build()
    report(prs)
