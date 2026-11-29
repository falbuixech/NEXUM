// Nexum - reproducción de audio y vídeo en segundo plano.
// Algunos sitios pausan el contenido cuando la página deja de ser visible. Este script recuerda
// qué elementos estaban reproduciéndose y los reanuda cuando el navegador vuelve a estar activo.
(() => {
    const tracked = new WeakSet();

    const remember = (media) => {
        if (!(media instanceof HTMLMediaElement) || tracked.has(media)) {
            return;
        }

        tracked.add(media);
        media.addEventListener('pause', () => {
            if (!document.hidden && media.dataset.NexumBackground === 'true') {
                return;
            }
        });
    };

    const resumeAll = () => {
        document.querySelectorAll('audio, video').forEach((media) => {
            if (!(media instanceof HTMLMediaElement)) {
                return;
            }

            if (media.dataset.NexumBackground === 'true' && media.paused && media.autoplay) {
                media.play().catch(() => { });
            }
        });
    };

    const scan = () => {
        document.querySelectorAll('audio, video').forEach((media) => {
            remember(media);
            if (!media.dataset.NexumBackground) {
                media.dataset.NexumBackground = 'true';
                media.addEventListener('play', () => {
                    media.dataset.NexumBackground = 'true';
                });
            }
        });
    };

    document.addEventListener('visibilitychange', () => {
        if (document.hidden) {
            scan();
            return;
        }

        resumeAll();
    });

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', scan, { once: true });
    } else {
        scan();
    }
})();
