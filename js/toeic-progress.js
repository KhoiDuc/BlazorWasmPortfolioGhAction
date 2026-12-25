// Helpers for the TOEIC progress tab: file download and activity-day tracking.
window.toeicProgress = window.toeicProgress || {
    download: function (filename, content) {
        var blob = new Blob([content], { type: 'application/json' });
        var url = URL.createObjectURL(blob);
        var a = document.createElement('a');
        a.href = url;
        a.download = filename || 'toeic-progress.json';
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        setTimeout(function () { URL.revokeObjectURL(url); }, 500);
    },
    markToday: function (storageKey) {
        try {
            var key = storageKey || 'toeic_activity_days';
            var list = JSON.parse(localStorage.getItem(key) || '[]');
            var today = new Date().toISOString().slice(0, 10);
            if (list.indexOf(today) < 0) {
                list.push(today);
                if (list.length > 120) list = list.slice(-120);
                localStorage.setItem(key, JSON.stringify(list));
            }
        } catch (e) { }
    }
};
