// Nexum - barra de desplazamiento compacta.
// Sustituye la barra nativa del motor por una más fina y coherente con el tema del sistema,
// sin alterar el desplazamiento horizontal de la página.
(() => {
    const styleId = 'Nexum-scrollbar-style';

    const apply = () => {
        const page = document.scrollingElement || document.documentElement;
        page.style.setProperty('overflow-x', 'hidden', 'important');

        if (document.getElementById(styleId)) {
            return;
        }

        const style = document.createElement('style');
        style.id = styleId;
        style.textContent = `
            :root {
                --Nexum-thumb: rgba(28, 28, 30, 0.38);
                --Nexum-thumb-hover: rgba(28, 28, 30, 0.58);
                --Nexum-thumb-active: rgba(28, 28, 30, 0.72);
            }

            @media (prefers-color-scheme: dark) {
                :root {
                    --Nexum-thumb: rgba(255, 255, 255, 0.32);
                    --Nexum-thumb-hover: rgba(255, 255, 255, 0.52);
                    --Nexum-thumb-active: rgba(255, 255, 255, 0.68);
                }
            }

            *::-webkit-scrollbar {
                width: 10px !important;
                height: 10px !important;
            }

            *::-webkit-scrollbar-track,
            *::-webkit-scrollbar-corner {
                background: transparent !important;
            }

            *::-webkit-scrollbar-thumb {
                min-height: 32px;
                background-color: var(--Nexum-thumb) !important;
                background-clip: content-box !important;
                border: 3px solid transparent !important;
                border-radius: 999px !important;
            }

            *::-webkit-scrollbar-thumb:hover {
                background-color: var(--Nexum-thumb-hover) !important;
            }

            *::-webkit-scrollbar-thumb:active {
                background-color: var(--Nexum-thumb-active) !important;
            }

            *::-webkit-scrollbar-button {
                display: none !important;
                width: 0 !important;
                height: 0 !important;
            }
        `;

        (document.head || document.documentElement).appendChild(style);
    };

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', apply, { once: true });
    } else {
        apply();
    }
})();
