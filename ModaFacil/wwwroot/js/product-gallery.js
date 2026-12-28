(() => {
    const gallery = document.querySelector('[data-product-gallery]');
    if (!gallery) return;
    const track = gallery.querySelector('.mf-gallery-track');
    if (!track) return;
    const slides = [...gallery.querySelectorAll('[data-gallery-image]')];
    const thumbnails = [...gallery.querySelectorAll('[data-gallery-thumbnail]')];
    const counter = gallery.querySelector('[data-gallery-counter]');
    const dialog = gallery.querySelector('dialog');
    const enlarged = gallery.querySelector('[data-gallery-enlarged]');
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    let selected = 0;
    const navigate = (index) => {
        const target = Math.max(0, Math.min(slides.length - 1, index));
        track.scrollTo({ left: target * track.clientWidth, behavior: reducedMotion.matches ? 'instant' : 'smooth' });
    };
    thumbnails.forEach((thumbnail, index) => thumbnail.addEventListener('click', (event) => {
        event.preventDefault();
        navigate(index);
    }));
    track.addEventListener('keydown', (event) => {
        if (event.key !== 'ArrowRight' && event.key !== 'ArrowLeft') return;
        event.preventDefault();
        navigate(selected + (event.key === 'ArrowRight' ? 1 : -1));
    });
    const observer = new IntersectionObserver((entries) => {
        for (const entry of entries) {
            if (!entry.isIntersecting) continue;
            selected = slides.indexOf(entry.target);
            counter.textContent = `Foto ${selected + 1} de ${slides.length}`;
            thumbnails.forEach((thumbnail, index) => thumbnail.setAttribute('aria-current', String(index === selected)));
        }
    }, { root: track, threshold: 0.6 });
    slides.forEach((slide) => {
        observer.observe(slide);
        slide.addEventListener('click', (event) => {
            if (!dialog?.showModal) return;
            event.preventDefault();
            enlarged.src = slide.href;
            enlarged.alt = slide.querySelector('img').alt;
            dialog.showModal();
        });
    });
})();
