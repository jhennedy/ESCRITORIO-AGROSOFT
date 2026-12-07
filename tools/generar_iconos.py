"""Genera src/Agrosoft.Desktop/Themes/Icons.xaml a partir de los íconos Lucide.

Fuente: lucide-static v0.469.0 (https://lucide.dev), licencia ISC.
Convierte cada elemento SVG (path, rect, circle, line, polyline) a la mini-sintaxis
de geometrías de WPF. Para agregar un ícono, copie los elementos hijos del <svg>
de Lucide en el diccionario ICONOS y ejecute:

    python tools/generar_iconos.py
"""
import re
from pathlib import Path

ICONOS = {
    "LayoutDashboard": ['<rect width="7" height="9" x="3" y="3" rx="1" />', '<rect width="7" height="5" x="14" y="3" rx="1" />', '<rect width="7" height="9" x="14" y="12" rx="1" />', '<rect width="7" height="5" x="3" y="16" rx="1" />'],
    "ClipboardList": ['<rect width="8" height="4" x="8" y="2" rx="1" ry="1" />', '<path d="M16 4h2a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h2" />', '<path d="M12 11h4" />', '<path d="M12 16h4" />', '<path d="M8 11h.01" />', '<path d="M8 16h.01" />'],
    "Radio": ['<path d="M4.9 19.1C1 15.2 1 8.8 4.9 4.9" />', '<path d="M7.8 16.2c-2.3-2.3-2.3-6.1 0-8.5" />', '<circle cx="12" cy="12" r="2" />', '<path d="M16.2 7.8c2.3 2.3 2.3 6.1 0 8.5" />', '<path d="M19.1 4.9C23 8.8 23 15.1 19.1 19" />'],
    "Package": ['<path d="M11 21.73a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73z" />', '<path d="M12 22V12" />', '<path d="m3.3 7 7.703 4.734a2 2 0 0 0 1.994 0L20.7 7" />', '<path d="m7.5 4.27 9 5.15" />'],
    "ChartColumn": ['<path d="M3 3v16a2 2 0 0 0 2 2h16" />', '<path d="M18 17V9" />', '<path d="M13 17V5" />', '<path d="M8 17v-3" />'],
    "Users": ['<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" />', '<circle cx="9" cy="7" r="4" />', '<path d="M22 21v-2a4 4 0 0 0-3-3.87" />', '<path d="M16 3.13a4 4 0 0 1 0 7.75" />'],
    "User": ['<path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2" />', '<circle cx="12" cy="7" r="4" />'],
    "Settings": ['<path d="M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z" />', '<circle cx="12" cy="12" r="3" />'],
    "LogOut": ['<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4" />', '<polyline points="16 17 21 12 16 7" />', '<line x1="21" x2="9" y1="12" y2="12" />'],
    "Bell": ['<path d="M10.268 21a2 2 0 0 0 3.464 0" />', '<path d="M3.262 15.326A1 1 0 0 0 4 17h16a1 1 0 0 0 .74-1.673C19.41 13.956 18 12.499 18 8A6 6 0 0 0 6 8c0 4.499-1.411 5.956-2.738 7.326" />'],
    "ChevronDown": ['<path d="m6 9 6 6 6-6" />'],
    "ChevronLeft": ['<path d="m15 18-6-6 6-6" />'],
    "ChevronRight": ['<path d="m9 18 6-6-6-6" />'],
    "BookOpen": ['<path d="M12 7v14" />', '<path d="M3 18a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h5a4 4 0 0 1 4 4 4 4 0 0 1 4-4h5a1 1 0 0 1 1 1v13a1 1 0 0 1-1 1h-6a3 3 0 0 0-3 3 3 3 0 0 0-3-3z" />'],
    "ShieldAlert": ['<path d="M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z" />', '<path d="M12 8v4" />', '<path d="M12 16h.01" />'],
    "ShoppingCart": ['<circle cx="8" cy="21" r="1" />', '<circle cx="19" cy="21" r="1" />', '<path d="M2.05 2.05h2l2.66 12.42a2 2 0 0 0 2 1.58h9.78a2 2 0 0 0 1.95-1.57l1.65-7.43H5.12" />'],
    "Map": ['<path d="M14.106 5.553a2 2 0 0 0 1.788 0l3.659-1.83A1 1 0 0 1 21 4.619v12.764a1 1 0 0 1-.553.894l-4.553 2.277a2 2 0 0 1-1.788 0l-4.212-2.106a2 2 0 0 0-1.788 0l-3.659 1.83A1 1 0 0 1 3 19.381V6.618a1 1 0 0 1 .553-.894l4.553-2.277a2 2 0 0 1 1.788 0z" />', '<path d="M15 5.764v15" />', '<path d="M9 3.236v15" />'],
    "Wallet": ['<path d="M19 7V4a1 1 0 0 0-1-1H5a2 2 0 0 0 0 4h15a1 1 0 0 1 1 1v4h-3a2 2 0 0 0 0 4h3a1 1 0 0 0 1-1v-2a1 1 0 0 0-1-1" />', '<path d="M3 5v14a2 2 0 0 0 2 2h15a1 1 0 0 0 1-1v-4" />'],
    "X": ['<path d="M18 6 6 18" />', '<path d="m6 6 12 12" />'],
    "Menu": ['<line x1="4" x2="20" y1="12" y2="12" />', '<line x1="4" x2="20" y1="6" y2="6" />', '<line x1="4" x2="20" y1="18" y2="18" />'],
    "CircleCheck": ['<circle cx="12" cy="12" r="10" />', '<path d="m9 12 2 2 4-4" />'],
    "Mail": ['<rect width="20" height="16" x="2" y="4" rx="2" />', '<path d="m22 7-8.97 5.7a1.94 1.94 0 0 1-2.06 0L2 7" />'],
    "Lock": ['<rect width="18" height="11" x="3" y="11" rx="2" ry="2" />', '<path d="M7 11V7a5 5 0 0 1 10 0v4" />'],
    "Eye": ['<path d="M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0" />', '<circle cx="12" cy="12" r="3" />'],
    "EyeOff": ['<path d="M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49" />', '<path d="M14.084 14.158a3 3 0 0 1-4.242-4.242" />', '<path d="M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143" />', '<path d="m2 2 20 20" />'],
    "Sprout": ['<path d="M7 20h10" />', '<path d="M10 20c5.5-2.5.8-6.4 3-10" />', '<path d="M9.5 9.4c1.1.8 1.8 2.2 2.3 3.7-2 .4-3.5.4-4.8-.3-1.2-.6-2.3-1.9-3-4.2 2.8-.5 4.4 0 5.5.8z" />', '<path d="M14.1 6a7 7 0 0 0-1.1 4c1.9-.1 3.3-.6 4.3-1.4 1-1 1.6-2.3 1.7-4.6-2.7.1-4 1-4.9 2z" />'],
    "CircleX": ['<circle cx="12" cy="12" r="10" />', '<path d="m15 9-6 6" />', '<path d="m9 9 6 6" />'],
    "Construction": ['<rect x="2" y="6" width="20" height="8" rx="1" />', '<path d="M17 14v7" />', '<path d="M7 14v7" />', '<path d="M17 3v3" />', '<path d="M7 3v3" />', '<path d="M10 14 2.3 6.3" />', '<path d="m14 6 7.7 7.7" />', '<path d="m8 6 8 8" />'],
    "ShieldX": ['<path d="M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z" />', '<path d="m14.5 9.5-5 5" />', '<path d="m9.5 9.5 5 5" />'],
    "LoaderCircle": ['<path d="M21 12a9 9 0 1 1-6.219-8.56" />'],
    "Info": ['<circle cx="12" cy="12" r="10" />', '<path d="M12 16v-4" />', '<path d="M12 8h.01" />'],
    "Bot": ['<path d="M12 8V4H8" />', '<rect width="16" height="12" x="4" y="8" rx="2" />', '<path d="M2 14h2" />', '<path d="M20 14h2" />', '<path d="M15 13v2" />', '<path d="M9 13v2" />'],
    "Send": ['<path d="M14.536 21.686a.5.5 0 0 0 .937-.024l6.5-19a.496.496 0 0 0-.635-.635l-19 6.5a.5.5 0 0 0-.024.937l7.93 3.18a2 2 0 0 1 1.112 1.11z" />', '<path d="m21.854 2.147-10.94 10.939" />'],
    # Spinner propio del prototipo (función Spinner de Login.tsx), no pertenece a Lucide.
    "Spinner": ['<path d="M12 2v4M12 18v4M4.93 4.93l2.83 2.83M16.24 16.24l2.83 2.83M2 12h4M18 12h4M4.93 19.07l2.83-2.83M16.24 7.76l2.83-2.83" />'],
    # Ingreso biométrico (pantalla de inicio de sesión).
    "ScanFace": ['<path d="M3 7V5a2 2 0 0 1 2-2h2" />', '<path d="M17 3h2a2 2 0 0 1 2 2v2" />', '<path d="M21 17v2a2 2 0 0 1-2 2h-2" />', '<path d="M7 21H5a2 2 0 0 1-2-2v-2" />', '<path d="M8 14s1.5 2 4 2 4-2 4-2" />', '<path d="M9 9h.01" />', '<path d="M15 9h.01" />'],
    "Mic": ['<path d="M12 2a3 3 0 0 0-3 3v7a3 3 0 0 0 6 0V5a3 3 0 0 0-3-3Z" />', '<path d="M19 10v2a7 7 0 0 1-14 0v-2" />', '<line x1="12" x2="12" y1="19" y2="22" />'],
    "PersonStanding": ['<circle cx="12" cy="5" r="1" />', '<path d="m9 20 3-6 3 6" />', '<path d="m6 8 6 2 6-2" />', '<path d="M12 10v4" />'],
    "Plus": ['<path d="M5 12h14" />', '<path d="M12 5v14" />'],
    "Minus": ['<path d="M5 12h14" />'],
    "Pencil": ['<path d="M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-.5.83l-1.321 4.352a.5.5 0 0 0 .623.622l4.353-1.32a2 2 0 0 0 .83-.497z" />', '<path d="m15 5 4 4" />'],
    "Trash2": ['<path d="M3 6h18" />', '<path d="M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6" />', '<path d="M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2" />', '<line x1="10" x2="10" y1="11" y2="17" />', '<line x1="14" x2="14" y1="11" y2="17" />'],
    "Search": ['<circle cx="11" cy="11" r="8" />', '<path d="m21 21-4.3-4.3" />'],
    "Calendar": ['<path d="M8 2v4" />', '<path d="M16 2v4" />', '<rect width="18" height="18" x="3" y="4" rx="2" />', '<path d="M3 10h18" />'],
    "CalendarDays": ['<path d="M8 2v4" />', '<path d="M16 2v4" />', '<rect width="18" height="18" x="3" y="4" rx="2" />', '<path d="M3 10h18" />', '<path d="M8 14h.01" />', '<path d="M12 14h.01" />', '<path d="M16 14h.01" />', '<path d="M8 18h.01" />', '<path d="M12 18h.01" />', '<path d="M16 18h.01" />'],
    "Check": ['<path d="M20 6 9 17l-5-5" />'],
    "FileText": ['<path d="M15 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V7Z" />', '<path d="M14 2v4a2 2 0 0 0 2 2h4" />', '<path d="M10 9H8" />', '<path d="M16 13H8" />', '<path d="M16 17H8" />'],
    "Camera": ['<path d="M14.5 4h-5L7 7H4a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2V9a2 2 0 0 0-2-2h-3l-2.5-3z" />', '<circle cx="12" cy="13" r="3" />'],
    "Download": ['<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" />', '<polyline points="7 10 12 15 17 10" />', '<line x1="12" x2="12" y1="15" y2="3" />'],
    "Printer": ['<path d="M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2" />', '<path d="M6 9V3a1 1 0 0 1 1-1h10a1 1 0 0 1 1 1v6" />', '<rect x="6" y="14" width="12" height="8" rx="1" />'],
    "ArrowLeft": ['<path d="m12 19-7-7 7-7" />', '<path d="M19 12H5" />'],
    "Clock": ['<circle cx="12" cy="12" r="10" />', '<polyline points="12 6 12 12 16 14" />'],
    "RefreshCw": ['<path d="M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8" />', '<path d="M21 3v5h-5" />', '<path d="M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16" />', '<path d="M8 16H3v5" />'],
    "AlignJustify": ['<path d="M3 12h18" />', '<path d="M3 18h18" />', '<path d="M3 6h18" />'],
    "List": ['<path d="M3 12h.01" />', '<path d="M3 18h.01" />', '<path d="M3 6h.01" />', '<path d="M8 12h13" />', '<path d="M8 18h13" />', '<path d="M8 6h13" />'],
    "UserRound": ['<circle cx="12" cy="8" r="5" />', '<path d="M20 21a8 8 0 0 0-16 0" />'],
    "UserPlus": ['<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" />', '<circle cx="9" cy="7" r="4" />', '<line x1="19" x2="19" y1="8" y2="14" />', '<line x1="22" x2="16" y1="11" y2="11" />'],
    "MapPin": ['<path d="M20 10c0 4.993-5.539 10.193-7.399 11.799a1 1 0 0 1-1.202 0C9.539 20.193 4 14.993 4 10a8 8 0 0 1 16 0" />', '<circle cx="12" cy="10" r="3" />'],
    "Image": ['<rect width="18" height="18" x="3" y="3" rx="2" ry="2" />', '<circle cx="9" cy="9" r="2" />', '<path d="m21 15-3.086-3.086a2 2 0 0 0-2.828 0L6 21" />'],
    "Beaker": ['<path d="M4.5 3h15" />', '<path d="M6 3v16a2 2 0 0 0 2 2h8a2 2 0 0 0 2-2V3" />', '<path d="M6 14h12" />'],
    "Bug": ['<path d="m8 2 1.88 1.88" />', '<path d="M14.12 3.88 16 2" />', '<path d="M9 7.13v-1a3.003 3.003 0 1 1 6 0v1" />', '<path d="M12 20c-3.3 0-6-2.7-6-6v-3a4 4 0 0 1 4-4h4a4 4 0 0 1 4 4v3c0 3.3-2.7 6-6 6" />', '<path d="M12 20v-9" />', '<path d="M6.53 9C4.6 8.8 3 7.1 3 5" />', '<path d="M6 13H2" />', '<path d="M3 21c0-2.1 1.7-3.9 3.8-4" />', '<path d="M20.97 5c0 2.1-1.6 3.8-3.5 4" />', '<path d="M22 13h-4" />', '<path d="M17.2 17c2.1.1 3.8 1.9 3.8 4" />'],
    "Droplets": ['<path d="M7 16.3c2.2 0 4-1.83 4-4.05 0-1.16-.57-2.26-1.71-3.19S7.29 6.75 7 5.3c-.29 1.45-1.14 2.84-2.29 3.76S3 11.1 3 12.25c0 2.22 1.8 4.05 4 4.05z" />', '<path d="M12.56 6.6A10.97 10.97 0 0 0 14 3.02c.5 2.5 2 4.9 4 6.5s3 3.5 3 5.5a6.98 6.98 0 0 1-11.91 4.97" />'],
    "FlaskConical": ['<path d="M10 2v7.527a2 2 0 0 1-.211.896L4.72 20.55a1 1 0 0 0 .9 1.45h12.76a1 1 0 0 0 .9-1.45l-5.069-10.127A2 2 0 0 1 14 9.527V2" />', '<path d="M8.5 2h7" />', '<path d="M7 16h10" />'],
    "Wheat": ['<path d="M2 22 16 8" />', '<path d="M3.47 12.53 5 11l1.53 1.53a3.5 3.5 0 0 1 0 4.94L5 19l-1.53-1.53a3.5 3.5 0 0 1 0-4.94Z" />', '<path d="M7.47 8.53 9 7l1.53 1.53a3.5 3.5 0 0 1 0 4.94L9 15l-1.53-1.53a3.5 3.5 0 0 1 0-4.94Z" />', '<path d="M11.47 4.53 13 3l1.53 1.53a3.5 3.5 0 0 1 0 4.94L13 11l-1.53-1.53a3.5 3.5 0 0 1 0-4.94Z" />', '<path d="M20 2h2v2a4 4 0 0 1-4 4h-2V6a4 4 0 0 1 4-4Z" />', '<path d="M11.47 17.47 13 19l-1.53 1.53a3.5 3.5 0 0 1-4.94 0L5 19l1.53-1.53a3.5 3.5 0 0 1 4.94 0Z" />', '<path d="M15.47 13.47 17 15l-1.53 1.53a3.5 3.5 0 0 1-4.94 0L9 15l1.53-1.53a3.5 3.5 0 0 1 4.94 0Z" />', '<path d="M19.47 9.47 21 11l-1.53 1.53a3.5 3.5 0 0 1-4.94 0L13 11l1.53-1.53a3.5 3.5 0 0 1 4.94 0Z" />'],
    "Leaf": ['<path d="M11 20A7 7 0 0 1 9.8 6.1C15.5 5 17 4.48 19 2c1 2 2 4.18 2 8 0 5.5-4.78 10-10 10Z" />', '<path d="M2 21c0-3 1.85-5.36 5.08-6C9.5 14.52 12 13 13 12" />'],
    "Sun": ['<circle cx="12" cy="12" r="4" />', '<path d="M12 2v2" />', '<path d="M12 20v2" />', '<path d="m4.93 4.93 1.41 1.41" />', '<path d="m17.66 17.66 1.41 1.41" />', '<path d="M2 12h2" />', '<path d="M20 12h2" />', '<path d="m6.34 17.66-1.41 1.41" />', '<path d="m19.07 4.93-1.41 1.41" />'],
    "ShieldCheck": ['<path d="M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z" />', '<path d="m9 12 2 2 4-4" />'],
    "Shield": ['<path d="M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z" />'],
    "Hash": ['<line x1="4" x2="20" y1="9" y2="9" />', '<line x1="4" x2="20" y1="15" y2="15" />', '<line x1="10" x2="8" y1="3" y2="21" />', '<line x1="16" x2="14" y1="3" y2="21" />'],
    "TrendingUp": ['<polyline points="22 7 13.5 15.5 8.5 10.5 2 17" />', '<polyline points="16 7 22 7 22 13" />'],
    "Wrench": ['<path d="M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94l-3.76 3.76z" />'],
    "Pause": ['<rect x="14" y="4" width="4" height="16" rx="1" />', '<rect x="6" y="4" width="4" height="16" rx="1" />'],
    "Play": ['<polygon points="6 3 20 12 6 21 6 3" />'],
    "ArrowDownToLine": ['<path d="M12 17V3" />', '<path d="m6 11 6 6 6-6" />', '<path d="M19 21H5" />'],
    "ArrowUpFromLine": ['<path d="m18 9-6-6-6 6" />', '<path d="M12 3v14" />', '<path d="M5 21h14" />'],
    "ArrowLeftRight": ['<path d="M8 3 4 7l4 4" />', '<path d="M4 7h16" />', '<path d="m16 21 4-4-4-4" />', '<path d="M20 17H4" />'],
    "QrCode": ['<rect width="5" height="5" x="3" y="3" rx="1" />', '<rect width="5" height="5" x="16" y="3" rx="1" />', '<rect width="5" height="5" x="3" y="16" rx="1" />', '<path d="M21 16h-3a2 2 0 0 0-2 2v3" />', '<path d="M21 21v.01" />', '<path d="M12 7v3a2 2 0 0 1-2 2H7" />', '<path d="M3 12h.01" />', '<path d="M12 3h.01" />', '<path d="M12 16v.01" />', '<path d="M16 12h1" />', '<path d="M21 12v.01" />', '<path d="M12 21v-1" />'],
    "Tag": ['<path d="M12.586 2.586A2 2 0 0 0 11.172 2H4a2 2 0 0 0-2 2v7.172a2 2 0 0 0 .586 1.414l8.704 8.704a2.426 2.426 0 0 0 3.42 0l6.58-6.58a2.426 2.426 0 0 0 0-3.42z" />', '<circle cx="7.5" cy="7.5" r=".5" />'],
    "Phone": ['<path d="M22 16.92v3a2 2 0 0 1-2.18 2 19.79 19.79 0 0 1-8.63-3.07 19.5 19.5 0 0 1-6-6 19.79 19.79 0 0 1-3.07-8.67A2 2 0 0 1 4.11 2h3a2 2 0 0 1 2 1.72 12.84 12.84 0 0 0 .7 2.81 2 2 0 0 1-.45 2.11L8.09 9.91a16 16 0 0 0 6 6l1.27-1.27a2 2 0 0 1 2.11-.45 12.84 12.84 0 0 0 2.81.7A2 2 0 0 1 22 16.92z" />'],
    "ImagePlus": ['<path d="M16 5h6" />', '<path d="M19 2v6" />', '<path d="M21 11.5V19a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h7.5" />', '<path d="m21 15-3.086-3.086a2 2 0 0 0-2.828 0L6 21" />', '<circle cx="9" cy="9" r="2" />'],
    "Activity": ['<path d="M22 12h-2.48a2 2 0 0 0-1.93 1.46l-2.35 8.36a.25.25 0 0 1-.48 0L9.24 2.18a.25.25 0 0 0-.48 0l-2.35 8.36A2 2 0 0 1 4.49 12H2" />'],
    "PlugZap": ['<path d="M6.3 20.3a2.4 2.4 0 0 0 3.4 0L12 18l-6-6-2.3 2.3a2.4 2.4 0 0 0 0 3.4Z" />', '<path d="m2 22 3-3" />', '<path d="M7.5 13.5 10 11" />', '<path d="M10.5 16.5 13 14" />', '<path d="m18 3-4 4h6l-4 4" />'],
    "LeafyGreen": ['<path d="M2 22c1.25-.987 2.27-1.975 3.9-2.2a5.56 5.56 0 0 1 3.8 1.5 4 4 0 0 0 6.187-2.353 3.5 3.5 0 0 0 3.69-5.116A3.5 3.5 0 0 0 20.95 8 3.5 3.5 0 1 0 16 3.05a3.5 3.5 0 0 0-5.831 1.373 3.5 3.5 0 0 0-5.116 3.69 4 4 0 0 0-2.348 6.155C3.499 15.42 4.409 16.712 4.2 18.1 3.926 19.743 3.014 20.732 2 22" />', '<path d="M2 22 17 7" />'],
    "TriangleAlert": ['<path d="m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3" />', '<path d="M12 9v4" />', '<path d="M12 17h.01" />'],
}


def num(valor: float) -> str:
    return str(int(valor)) if float(valor).is_integer() else repr(float(valor))


def atributos(elemento: str) -> dict:
    return dict(re.findall(r'([\w-]+)="([^"]*)"', elemento))


NUMERO = r"-?(?:\d+\.?\d*|\.\d+)"


def absolutizar_inicio(d: str) -> str:
    """En SVG cada <path> empieza desde (0,0), así que un 'm' inicial es absoluto.
    Al unir varios paths en una sola geometría, ese 'm' pasaría a ser relativo al
    punto anterior; por eso se convierte en 'M x y' seguido de 'l' para los pares
    implícitos que siguen (que en SVG son líneas relativas)."""
    d = d.strip()
    m = re.match(rf"^m\s*({NUMERO})[\s,]*({NUMERO})(.*)$", d, re.S)
    if not m:
        return d
    x, y, resto = m.group(1), m.group(2), m.group(3).strip()
    if resto and re.match(r"^[-\d.]", resto):
        resto = "l" + resto
    return f"M{x} {y} {resto}".strip()


def a_geometria(elemento: str) -> str:
    etiqueta = re.match(r"<(\w+)", elemento).group(1)
    a = atributos(elemento)
    if etiqueta == "path":
        return absolutizar_inicio(a["d"])
    if etiqueta == "circle":
        cx, cy, r = (float(a[k]) for k in ("cx", "cy", "r"))
        return (f"M{num(cx - r)},{num(cy)} A{num(r)},{num(r)} 0 1 0 {num(cx + r)},{num(cy)} "
                f"A{num(r)},{num(r)} 0 1 0 {num(cx - r)},{num(cy)} Z")
    if etiqueta == "line":
        return f"M{a['x1']},{a['y1']} L{a['x2']},{a['y2']}"
    if etiqueta in ("polyline", "polygon"):
        p = a["points"].split()
        puntos = [f"{p[i]},{p[i + 1]}" for i in range(0, len(p), 2)]
        return "M" + " L".join(puntos) + (" Z" if etiqueta == "polygon" else "")
    if etiqueta == "rect":
        x, y, w, h = (float(a.get(k, 0)) for k in ("x", "y", "width", "height"))
        rx = float(a.get("rx", a.get("ry", 0)))
        ry = float(a.get("ry", rx))
        if rx == 0:
            return f"M{num(x)},{num(y)} H{num(x + w)} V{num(y + h)} H{num(x)} Z"
        return (f"M{num(x + rx)},{num(y)} H{num(x + w - rx)} A{num(rx)},{num(ry)} 0 0 1 {num(x + w)},{num(y + ry)} "
                f"V{num(y + h - ry)} A{num(rx)},{num(ry)} 0 0 1 {num(x + w - rx)},{num(y + h)} "
                f"H{num(x + rx)} A{num(rx)},{num(ry)} 0 0 1 {num(x)},{num(y + h - ry)} "
                f"V{num(y + ry)} A{num(rx)},{num(ry)} 0 0 1 {num(x + rx)},{num(y)} Z")
    raise ValueError(f"Elemento SVG no soportado: {etiqueta}")


def main() -> None:
    lineas = [
        "<!--",
        "  Iconos Lucide (https://lucide.dev) - lucide-static v0.469.0 - Licencia ISC.",
        "  Copyright (c) Lucide Contributors 2022. Partes derivadas de Feather (MIT), Copyright (c) 2013-2022 Cole Bemis.",
        "  ARCHIVO GENERADO por tools/generar_iconos.py. No editar a mano.",
        "  Las geometrias usan el lienzo de 24x24 de Lucide y se dibujan con trazo mediante el control Icon.",
        "-->",
        '<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"',
        '                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">',
    ]
    for nombre, elementos in ICONOS.items():
        datos = " ".join(a_geometria(e) for e in elementos)
        lineas.append(f'    <Geometry x:Key="Icon.{nombre}">{datos}</Geometry>')
    lineas.append("</ResourceDictionary>")
    destino = Path(__file__).resolve().parent.parent / "src" / "Agrosoft.Desktop" / "Themes" / "Icons.xaml"
    destino.parent.mkdir(parents=True, exist_ok=True)
    destino.write_text("\n".join(lineas) + "\n", encoding="utf-8")
    print(f"{len(ICONOS)} iconos escritos en {destino}")


if __name__ == "__main__":
    main()
