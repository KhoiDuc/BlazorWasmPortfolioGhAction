// Dedicated TOEIC topic audio lesson player using the browser Web Speech API.
// Supports continuous playback, word repetition, shadowing pauses, loop mode, and live UI sync.
window.ToeicAudio = (() => {
    let dotNetRef = null;
    let items = [];
    let queue = [];
    let queueIndex = 0;
    let currentWordIndex = 0;
    let isPlaying = false;
    let isPaused = false;
    let pauseTimer = null;
    let sessionToken = 0;

    let options = {
        mode: "en_vi_ex", // "en_vi_ex" | "en_vi" | "en_only"
        rate: 0.9,
        repeatWord: 1,
        shadowPauseMs: 1500,
        loopAll: false
    };

    // Select the best available voice for the requested language prefix (e.g. "en" or "vi").
    function pickVoice(langPrefix) {
        if (!("speechSynthesis" in window)) return null;
        const voices = window.speechSynthesis.getVoices() || [];
        const exact = voices.find(v => v.lang.toLowerCase().startsWith(langPrefix + "-") && v.localService)
            || voices.find(v => v.lang.toLowerCase().startsWith(langPrefix + "-"))
            || voices.find(v => v.lang.toLowerCase().startsWith(langPrefix));
        return exact || null;
    }

    function clearTimers() {
        if (pauseTimer !== null) {
            clearTimeout(pauseTimer);
            pauseTimer = null;
        }
    }

    function notifyProgress(phase) {
        if (!dotNetRef) return;
        try {
            dotNetRef.invokeMethodAsync("OnAudioProgress", currentWordIndex, phase, isPlaying, isPaused);
        } catch {
            // Ignore if component was disposed
        }
    }

    function notifyCompleted() {
        if (!dotNetRef) return;
        try {
            dotNetRef.invokeMethodAsync("OnAudioCompleted");
        } catch {
            // Ignore if component was disposed
        }
    }

    // Build a flat segment queue starting from startWordIdx.
    function buildQueue(startWordIdx) {
        const result = [];
        const hasViVoice = !!pickVoice("vi");
        const repeatCount = Math.max(1, Math.min(3, options.repeatWord || 1));

        for (let wIdx = startWordIdx; wIdx < items.length; wIdx++) {
            const item = items[wIdx];
            if (!item || !item.en) continue;

            // 1. English word repetitions with optional shadowing pause
            for (let r = 0; r < repeatCount; r++) {
                result.push({
                    type: "speak",
                    lang: "en-US",
                    text: item.en,
                    wordIndex: wIdx,
                    phase: "en"
                });
                if (options.shadowPauseMs > 0) {
                    result.push({
                        type: "pause",
                        durationMs: options.shadowPauseMs,
                        wordIndex: wIdx,
                        phase: "shadow"
                    });
                }
            }

            // 2. Vietnamese meaning (only spoken if a Vietnamese voice is available)
            if ((options.mode === "en_vi" || options.mode === "en_vi_ex") && item.vi && hasViVoice) {
                result.push({
                    type: "speak",
                    lang: "vi-VN",
                    text: item.vi,
                    wordIndex: wIdx,
                    phase: "vi"
                });
            }

            // 3. English example sentence + shadowing pause
            if ((options.mode === "en_vi_ex" || options.mode === "en_only") && item.example) {
                result.push({
                    type: "speak",
                    lang: "en-US",
                    text: item.example,
                    wordIndex: wIdx,
                    phase: "example"
                });
                if (options.shadowPauseMs > 0) {
                    result.push({
                        type: "pause",
                        durationMs: options.shadowPauseMs,
                        wordIndex: wIdx,
                        phase: "shadow"
                    });
                }
            }
        }

        return result;
    }

    function stepQueue(token) {
        if (token !== sessionToken || !isPlaying || isPaused) return;

        if (queueIndex >= queue.length) {
            if (options.loopAll && items.length > 0) {
                queue = buildQueue(0);
                queueIndex = 0;
                currentWordIndex = 0;
                stepQueue(token);
                return;
            }
            isPlaying = false;
            isPaused = false;
            notifyCompleted();
            return;
        }

        const seg = queue[queueIndex];
        currentWordIndex = seg.wordIndex;
        notifyProgress(seg.phase);

        if (seg.type === "pause") {
            clearTimers();
            pauseTimer = setTimeout(() => {
                if (token !== sessionToken || !isPlaying || isPaused) return;
                queueIndex++;
                stepQueue(token);
            }, seg.durationMs);
            return;
        }

        const utterance = new SpeechSynthesisUtterance(seg.text);
        utterance.lang = seg.lang;
        utterance.rate = seg.lang.startsWith("vi") ? Math.min(1.1, (options.rate || 0.9) + 0.05) : (options.rate || 0.9);

        const voice = pickVoice(seg.lang.startsWith("vi") ? "vi" : "en");
        if (voice) {
            utterance.voice = voice;
        }

        utterance.onend = () => {
            if (token !== sessionToken || !isPlaying || isPaused) return;
            queueIndex++;
            stepQueue(token);
        };

        utterance.onerror = () => {
            if (token !== sessionToken || !isPlaying || isPaused) return;
            queueIndex++;
            stepQueue(token);
        };

        window.speechSynthesis.speak(utterance);
    }

    function stopInternal(notify) {
        sessionToken++;
        clearTimers();
        if ("speechSynthesis" in window) {
            window.speechSynthesis.cancel();
        }
        isPlaying = false;
        isPaused = false;
        if (notify) {
            notifyProgress("idle");
        }
    }

    return {
        init(ref) {
            dotNetRef = ref;
            if ("speechSynthesis" in window) {
                // Trigger voice list population in Chromium browsers
                window.speechSynthesis.getVoices();
            }
        },

        checkVoices() {
            const supported = "speechSynthesis" in window;
            if (!supported) {
                return { supported: false, hasEn: false, hasVi: false };
            }
            const voices = window.speechSynthesis.getVoices() || [];
            const hasEn = voices.some(v => v.lang.toLowerCase().startsWith("en"));
            const hasVi = voices.some(v => v.lang.toLowerCase().startsWith("vi"));
            return { supported, hasEn, hasVi };
        },

        startLesson(newItems, newOptions, startWordIndex = 0) {
            if (!("speechSynthesis" in window)) return false;
            stopInternal(false);

            items = Array.isArray(newItems) ? newItems : [];
            if (newOptions) {
                options = { ...options, ...newOptions };
            }
            if (items.length === 0) return false;

            const safeStart = Math.max(0, Math.min(startWordIndex, items.length - 1));
            currentWordIndex = safeStart;
            queue = buildQueue(safeStart);
            queueIndex = 0;
            isPlaying = true;
            isPaused = false;

            const token = ++sessionToken;
            stepQueue(token);
            return true;
        },

        pause() {
            if (!isPlaying || isPaused) return;
            isPaused = true;
            sessionToken++;
            clearTimers();
            if ("speechSynthesis" in window) {
                window.speechSynthesis.cancel();
            }
            notifyProgress("paused");
        },

        resume() {
            if (!isPlaying || !isPaused) return;
            isPaused = false;
            // Re-align queueIndex to the start of the current word so the resumed word plays cleanly
            const wordStartIdx = queue.findIndex(q => q.wordIndex === currentWordIndex);
            if (wordStartIdx >= 0) {
                queueIndex = wordStartIdx;
            }
            const token = ++sessionToken;
            stepQueue(token);
        },

        stop() {
            stopInternal(true);
            currentWordIndex = 0;
        },

        jumpToWord(wordIndex) {
            if (items.length === 0) return;
            const target = Math.max(0, Math.min(wordIndex, items.length - 1));
            stopInternal(false);
            currentWordIndex = target;
            queue = buildQueue(target);
            queueIndex = 0;
            isPlaying = true;
            isPaused = false;
            const token = ++sessionToken;
            stepQueue(token);
        },

        updateOptions(newOptions) {
            const prevMode = options.mode;
            const prevRepeat = options.repeatWord;
            options = { ...options, ...newOptions };

            if (isPlaying && (prevMode !== options.mode || prevRepeat !== options.repeatWord)) {
                const wasPaused = isPaused;
                const savedWordIdx = currentWordIndex;
                stopInternal(false);
                queue = buildQueue(savedWordIdx);
                queueIndex = 0;
                currentWordIndex = savedWordIdx;
                isPlaying = true;
                isPaused = wasPaused;
                if (!wasPaused) {
                    const token = ++sessionToken;
                    stepQueue(token);
                } else {
                    notifyProgress("paused");
                }
            }
        },

        dispose() {
            stopInternal(false);
            dotNetRef = null;
            items = [];
            queue = [];
        }
    };
})();
