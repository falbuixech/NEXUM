// Nexum - recargar tirando hacia abajo.
// Solo se activa cuando la aplicación lo permite (window.__NexumPullToRefreshEnabled) y cuando la
// página está en el inicio del documento, para no interferir con el desplazamiento normal.
(() => {
    let startY = null;
    let pulled = false;

    const threshold = 90;

    const atTop = () => (document.scrollingElement || document.documentElement).scrollTop <= 0;

    window.addEventListener('touchstart', (event) => {
        if (window.__NexumPullToRefreshEnabled !== true || !atTop() || event.touches.length !== 1) {
            startY = null;
            return;
        }

        startY = event.touches[0].clientY;
        pulled = false;
    }, { passive: true });

    window.addEventListener('touchmove', (event) => {
        if (startY === null || event.touches.length !== 1) {
            return;
        }

        const delta = event.touches[0].clientY - startY;
        pulled = delta > threshold && atTop();
    }, { passive: true });

    window.addEventListener('touchend', () => {
        if (pulled) {
            location.reload();
        }

        startY = null;
        pulled = false;
    }, { passive: true });
})();
