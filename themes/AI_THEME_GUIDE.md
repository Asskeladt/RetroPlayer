# RetroPlayer v3.0 — AI Theme Specification (`AI_THEME_GUIDE.md`)

Этот файл предназначен для любых нейросетей (ChatGPT, Claude, Gemini и др.).
Просто скорми этот файл нейронке и напиши, какую тему ты хочешь — например:
> *"Сделай тему в неоново-красном стиле, убери кота и перенеси плейлист налево."*

Готовый `.json` файл нужно положить в папку `themes/` и нажать `[ RELOAD ]` в меню `[ THEME ]` (перезапуск не нужен).

---

## 1. Структура JSON-файла темы

```json
{
  "id": "unique_theme_id",
  "name": "DISPLAY NAME",
  "author": "Your Name / AI",
  "colors": {
    "bg": "#040B06",
    "panelBg": "#061109",
    "accent": "#3EFF7D",
    "accentDim": "#1D7A3E",
    "text": "#C8FFD9",
    "border": "#26A854",
    "glow": "rgba(62, 255, 125, 0.35)"
  },
  "font": "'Consolas', 'Courier New', monospace",
  "crtScanlines": true,
  "layout": {
    "columns": ["disk", "center", "playlist"],
    "widths": ["31%", "34%", "35%"],
    "visible": {
      "disk": true,
      "mascot": true,
      "lyrics": true,
      "playlist": true,
      "vuMeter": true
    }
  },
  "customBanner": ""
}
```

## 2. Доступные колонки (`layout.columns`)
Порядок массива определяет порядок колонок слева направо на главном экране (`F1: PLAYER`):
- `"disk"` — левая панель визуализатора диска/обложки, радиофильтра и VU-метра.
- `"center"` — центральная панель с ASCII-котом, текстами песен и блоком времени/трека.
- `"playlist"` — правая панель со скроллящимся списком треков и поиском.

Например, чтобы перенести плейлист налево:
`"columns": ["playlist", "center", "disk"]`

## 3. Видимость блоков (`layout.visible`)
Любой из блоков можно скрыть (`false`):
- `disk` — скрыть всю колонку диска
- `mascot` — скрыть ASCII-кота
- `lyrics` — скрыть блок текстов песен
- `playlist` — скрыть колонку плейлиста
- `vuMeter` — скрыть нижнюю телеметрию и VU-метр в колонке диска

## 4. Кастомный текст / ASCII-баннер (`customBanner`)
Необязательная строка (поддерживает перенос `
`), которая отобразится в верхней части центральной колонки.
