// Case şablonlarındaki (index.html, cargo details.html) Tailwind tema ayarı, tek dosyada.
// _PublicLayout'ta Tailwind CDN script'inden HEMEN SONRA yüklenir.
tailwind.config = {
    darkMode: "class",
    theme: {
        extend: {
            "colors": {
                "surface-container-high": "#dce9ff",
                "tertiary-container": "#171e24",
                "tertiary-fixed": "#dce3eb",
                "on-surface-variant": "#43474e",
                "on-secondary-container": "#603100",
                "outline": "#74777e",
                "secondary-fixed": "#ffdcc3",
                "secondary": "#904d00",
                "background": "#f8f9ff",
                "inverse-on-surface": "#eaf1ff",
                "error": "#ba1a1a",
                "on-background": "#0b1c30",
                "on-tertiary-fixed-variant": "#40484e",
                "on-primary-fixed-variant": "#2f4868",
                "surface-bright": "#f8f9ff",
                "primary-fixed-dim": "#afc8ee",
                "primary-fixed": "#d3e3ff",
                "on-secondary-fixed": "#2f1500",
                "primary-container": "#001e3c",
                "surface-container-highest": "#d3e4fe",
                "on-primary-fixed": "#001c39",
                "primary": "#00040c",
                "on-primary": "#ffffff",
                "secondary-fixed-dim": "#ffb77d",
                "surface-variant": "#d3e4fe",
                "surface-dim": "#cbdbf5",
                "error-container": "#ffdad6",
                "on-tertiary-container": "#7f868d",
                "on-secondary-fixed-variant": "#6e3900",
                "outline-variant": "#c4c6ce",
                "surface-container": "#e5eeff",
                "inverse-surface": "#213145",
                "on-primary-container": "#6f87aa",
                "tertiary-fixed-dim": "#c0c7cf",
                "on-tertiary-fixed": "#151c22",
                "on-surface": "#0b1c30",
                "on-tertiary": "#ffffff",
                "surface-container-low": "#eff4ff",
                "inverse-primary": "#afc8ee",
                "on-error-container": "#93000a",
                "surface-tint": "#486081",
                "surface-container-lowest": "#ffffff",
                "on-error": "#ffffff",
                "surface": "#f8f9ff",
                "tertiary": "#000307",
                "secondary-container": "#fd8b00",
                "on-secondary": "#ffffff"
            },
            "borderRadius": {
                "DEFAULT": "0.25rem",
                "lg": "0.5rem",
                "xl": "0.75rem",
                "full": "9999px"
            },
            "spacing": {
                "section-padding": "4rem",
                "container-max-width": "1200px",
                "stack-sm": "0.5rem",
                "stack-md": "1rem",
                "stack-lg": "2rem",
                "gutter": "1.5rem",
                "margin-mobile": "1rem"
            },
            "fontFamily": {
                "status-label": ["Hanken Grotesk"],
                "body-lg": ["Hanken Grotesk"],
                "headline-lg-mobile": ["Hanken Grotesk"],
                "headline-md": ["Hanken Grotesk"],
                "headline-lg": ["Hanken Grotesk"],
                "body-md": ["Hanken Grotesk"],
                "headline-xl": ["Hanken Grotesk"],
                "label-caps": ["Hanken Grotesk"]
            },
            "fontSize": {
                "status-label": ["13px", { "lineHeight": "18px", "fontWeight": "600" }],
                "body-lg": ["18px", { "lineHeight": "28px", "fontWeight": "400" }],
                "headline-lg-mobile": ["28px", { "lineHeight": "36px", "fontWeight": "600" }],
                "headline-md": ["24px", { "lineHeight": "32px", "fontWeight": "600" }],
                "headline-lg": ["32px", { "lineHeight": "40px", "letterSpacing": "-0.01em", "fontWeight": "600" }],
                "body-md": ["16px", { "lineHeight": "24px", "fontWeight": "400" }],
                "headline-xl": ["40px", { "lineHeight": "48px", "letterSpacing": "-0.02em", "fontWeight": "700" }],
                "label-caps": ["12px", { "lineHeight": "16px", "letterSpacing": "0.05em", "fontWeight": "700" }]
            }
        }
    }
}
    
