window.app = {
    page: null,

    createObjectUrl: function (fileInput) {
        if (fileInput.files.length > 0) {
            var file = fileInput.files[0];
            var url = window.URL.createObjectURL(file);
            if (window.app.page) {
                window.app.page.invokeMethodAsync('SetBlobUrl', url);
            }
        }
    },

    showFileSelector: function (elementId) {
        var fileSelector = document.getElementById(elementId);
        if (fileSelector) {
            fileSelector.click();
        }
    },

    registerPage: function (pageRef) {
        window.app.page = pageRef;
    }
};

window.skipToContent = function () {
    var main = document.getElementById('main-content');
    if (main) {
        main.focus();
        main.scrollIntoView();
    }
};

function getUserAgent() {
    return navigator.userAgent;
}

window.getUserAgent = getUserAgent;
window.clipboardCopy = {
    copyText: function (text) {
        navigator.clipboard.writeText(text).then(function () {
            console.log(text);
        })
            .catch(function (error) {
                alert(error);
            });
    }
};
window.downloadFileFromStream = async (fileName, contentStreamReference) => {
    const arrayBuffer = await contentStreamReference.arrayBuffer();
    const blob = new Blob([arrayBuffer]);
    const url = URL.createObjectURL(blob);
    const anchorElement = document.createElement('a');
    anchorElement.href = url;
    anchorElement.download = fileName ?? '';
    anchorElement.click();
    anchorElement.remove();
    URL.revokeObjectURL(url);
}

// Route navigation progress bar
window.routeProgress = {
    show() {
        const bar = document.getElementById('route-progress');
        if (bar) bar.classList.add('is-loading');
    },
    hide() {
        const bar = document.getElementById('route-progress');
        if (bar) { bar.classList.remove('is-loading'); }
    }
};
function initializeScrollProgress() {
    const $ = document.querySelector.bind(document);
    const scroll = $('.progress');

    if (!scroll) {
        return;
    }

    function updateScroll() {
        const scrollTop = window.scrollY || document.documentElement.scrollTop;
        const height = document.documentElement.scrollHeight - document.documentElement.clientHeight;
        const scrollHeight = height > 0 ? Math.round((scrollTop * 100) / height) : 0;

        scroll.style.display = scrollTop > 0 ? 'flex' : 'none';
        scroll.style.background = `conic-gradient(var(--progress-ring-active) ${scrollHeight}%, var(--progress-ring-track) ${scrollHeight}%)`;
    }

    scroll.addEventListener('click', () => {
        window.scrollTo({ top: 0, left: 0, behavior: 'smooth' });
    });

    window.addEventListener('scroll', updateScroll, { passive: true });
    updateScroll();
}

function initializeStarfield() {
    const section = document.querySelector('.hero');

    if (!section) {
        return;
    }

    let layer = section.querySelector('.hero-starfield');
    if (!layer) {
        layer = document.createElement('div');
        layer.className = 'hero-starfield';
        layer.setAttribute('aria-hidden', 'true');
        section.insertBefore(layer, section.firstChild);
    } else {
        layer.replaceChildren();
    }

    const count = 800;
    for (let i = 0; i < count; i++) {
        const star = document.createElement('i');
        const x = Math.floor(Math.random() * window.innerWidth);
        const y = Math.floor(Math.random() * window.innerHeight);
        const size = Math.random() * 4;
        const duration = Math.random() * 2;

        star.style.left = `${x}px`;
        star.style.top = `${y}px`;
        star.style.width = `${1 + size}px`;
        star.style.height = `${1 + size}px`;
        star.style.animationDuration = `${duration * 2}s`;
        star.style.animationDelay = `${duration}s`;

        layer.appendChild(star);
    }
}

window.carouselFunctions = {
    initializeCarousel: function () {
        let currentSlide = 0;
        const slides = document.querySelectorAll('.carousel-image');

        return {
            changeSlide: function (direction) {
                if (slides.length === 0) return;

                slides[currentSlide].classList.remove('active');

                currentSlide += direction;
                if (currentSlide >= slides.length) currentSlide = 0;
                if (currentSlide < 0) currentSlide = slides.length - 1;

                slides[currentSlide].classList.add('active');
            }
        };
    }
};

window.scrollToSection = function (sectionId) {
    const el = document.getElementById(sectionId);
    if (el) {
        el.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
};

window.scrollToTop = function () {
    const behavior = window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth';
    const home = document.getElementById('home');

    if (home) {
        home.scrollIntoView({ behavior, block: 'start' });
        return;
    }

    window.scrollTo({ top: 0, left: 0, behavior });
    document.documentElement.scrollTop = 0;
    document.body.scrollTop = 0;
};
/* Cuộn một element vào vùng nhìn thấy (tôn trọng prefers-reduced-motion). */
window.scrollElementToView = function (el) {
    if (!el) return;
    var behavior = window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth';
    el.scrollIntoView({ behavior: behavior, block: 'start' });
};

/* =============================================================================
   XSCROLL — báo hiệu thanh tab ngang còn nội dung bị cắt
   Gắn .xscroll lên vùng cuộn; helper sẽ bật/tắt .has-xscroll-left / -right
   trên phần tử cha để CSS (.xscroll-fade) hiện gradient mờ ở mép.
   ============================================================================= */
window.xscroll = (function () {
    var scheduled = false;

    function sync(el) {
        var shell = el.parentElement;
        if (!shell) return;

        var max = el.scrollWidth - el.clientWidth;
        var canScroll = max > 1;

        shell.classList.toggle('has-xscroll-left', canScroll && el.scrollLeft > 2);
        shell.classList.toggle('has-xscroll-right', canScroll && el.scrollLeft < max - 2);
    }

    function bind(el) {
        if (el.dataset.xscrollBound === '1') return;
        el.dataset.xscrollBound = '1';

        el.addEventListener('scroll', function () { sync(el); }, { passive: true });

        if (window.ResizeObserver) {
            new ResizeObserver(function () { sync(el); }).observe(el);
        }
    }

    function scan() {
        scheduled = false;
        document.querySelectorAll('.xscroll').forEach(function (el) {
            bind(el);
            sync(el);
        });
    }

    function schedule() {
        if (scheduled) return;
        scheduled = true;
        window.requestAnimationFrame(scan);
    }

    return { refresh: schedule };
})();

(function () {
    function start() {
        window.xscroll.refresh();

        // Blazor có thể render lại/thay thế các thanh tab => quét lại khi DOM đổi.
        new MutationObserver(function () { window.xscroll.refresh(); })
            .observe(document.body, { childList: true, subtree: true });

        window.addEventListener('resize', function () { window.xscroll.refresh(); });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', start);
    } else {
        start();
    }
})();