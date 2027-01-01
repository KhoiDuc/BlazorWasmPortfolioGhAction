// Dedicated TOEIC topic audio lesson player using the browser Web Speech API
// with an automatic HTML5 audio fallback for Vietnamese when no local vi-VN voice exists.
window.ToeicAudio = (() => {
    let dotNetRef = null;
    let items = [];
    let queue = [];
    let queueIndex = 0;
    let currentWordIndex = 0;
    let isPlaying = false;
    let isPaused = false;
    let pauseTimer = null;
    let currentAudio = null;
    let sessionToken = 0;

    let options = {
        mode: "en_vi_ex", // "en_vi_ex" | "vi_en_ex" | "en_vi" | "en_only"
        rate: 0.9,
        repeatWord: 1,
        shadowPauseMs: 1500,
        loopAll: false
    };

    // Select the best available voice for the requested language prefix (e.g. "en" or "vi").
    function pickVoice(langPrefix) {
        if (!("speechSynthesis" in window)) return null;
        const voices = window.speechSynthesis.getVoices() || [];
        const p = langPrefix.toLowerCase();
        return voices.find(v => {
                const l = v.lang.toLowerCase();
                return (l.startsWith(p + "-") || l.startsWith(p + "_")) && v.localService;
            })
            || voices.find(v => {
                const l = v.lang.toLowerCase();
                return l.startsWith(p + "-") || l.startsWith(p + "_");
            })
            || voices.find(v => v.lang.toLowerCase().startsWith(p))
            || null;
    }

    function clearTimers() {
        if (pauseTimer !== null) {
            clearTimeout(pauseTimer);
            pauseTimer = null;
        }
    }

    function stopCurrentAudio() {
        if (currentAudio) {
            try {
                currentAudio.onended = null;
                currentAudio.onerror = null;
                currentAudio.pause();
                currentAudio.src = "";
            } catch {
                // Ignore cleanup errors
            }
            currentAudio = null;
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

    // Play Vietnamese meaning via fallback audio stream when browser lacks a vi-VN SpeechSynthesis voice.
    function speakVietnameseFallback(text, token) {
        stopCurrentAudio();
        const url = `https://translate.googleapis.com/translate_tts?ie=UTF-8&client=gtx&tl=vi&q=${encodeURIComponent(text)}`;
        const audio = new Audio(url);
        audio.playbackRate = Math.min(1.25, Math.max(0.75, (options.rate || 0.9) + 0.05));
        currentAudio = audio;

        const advance = () => {
            if (currentAudio === audio) currentAudio = null;
            if (token !== sessionToken || !isPlaying || isPaused) return;
            queueIndex++;
            stepQueue(token);
        };

        audio.onended = advance;
        audio.onerror = advance;

        const playPromise = audio.play();
        if (playPromise && typeof playPromise.catch === "function") {
            playPromise.catch(() => advance());
        }
    }

    // Build a flat segment queue starting from startWordIdx.
    function buildQueue(startWordIdx) {
        const result = [];
        const repeatCount = Math.max(1, Math.min(3, options.repeatWord || 1));

        for (let wIdx = startWordIdx; wIdx < items.length; wIdx++) {
            const item = items[wIdx];
            if (!item || !item.en) continue;

            // Spoken transition cue between consecutive words across all modes
            if (wIdx > startWordIdx) {
                result.push({
                    type: "speak",
                    lang: "en-US",
                    text: "Next word.",
                    wordIndex: wIdx,
                    phase: "transition"
                });
            }

            // Meaning-first mode: Vietnamese meaning -> English word -> English example
            if (options.mode === "vi_en_ex") {
                if (item.vi) {
                    result.push({
                        type: "speak",
                        lang: "vi-VN",
                        text: item.vi,
                        wordIndex: wIdx,
                        phase: "vi"
                    });
                }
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
                if (item.example) {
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
                continue;
            }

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

            // 2. Vietnamese meaning (uses native vi-VN voice or automatic fallback audio)
            if ((options.mode === "en_vi" || options.mode === "en_vi_ex") && item.vi) {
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

        const isVi = seg.lang.startsWith("vi");
        const voice = pickVoice(isVi ? "vi" : "en");

        if (isVi && !voice) {
            speakVietnameseFallback(seg.text, token);
            return;
        }

        const utterance = new SpeechSynthesisUtterance(seg.text);
        utterance.lang = seg.lang;
        utterance.rate = isVi ? Math.min(1.1, (options.rate || 0.9) + 0.05) : (options.rate || 0.9);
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
        stopCurrentAudio();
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
                window.speechSynthesis.getVoices();
                window.speechSynthesis.onvoiceschanged = () => {
                    if (dotNetRef) {
                        try {
                            dotNetRef.invokeMethodAsync("OnVoicesUpdated", this.checkVoices());
                        } catch {
                            // Ignore if disposed
                        }
                    }
                };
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
            stopCurrentAudio();
            if ("speechSynthesis" in window) {
                window.speechSynthesis.cancel();
            }
            notifyProgress("paused");
        },

        resume() {
            if (!isPlaying || !isPaused) return;
            isPaused = false;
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

        speak(text) {
            if (!("speechSynthesis" in window) || !text) return;
            window.speechSynthesis.cancel();
            const u = new SpeechSynthesisUtterance(text);
            u.lang = "en-US";
            u.rate = 0.88;
            window.speechSynthesis.speak(u);
        },

        playBeep() {
            try {
                const AudioCtx = window.AudioContext || window.webkitAudioContext;
                if (!AudioCtx) return;
                const ctx = new AudioCtx();
                const osc = ctx.createOscillator();
                const g = ctx.createGain();
                osc.connect(g);
                g.connect(ctx.destination);
                osc.frequency.value = 880;
                g.gain.value = 0.25;
                osc.start();
                setTimeout(() => {
                    try { osc.stop(); ctx.close(); } catch { }
                }, 400);
            } catch { }
        },

        recorder: {
            mediaRecorder: null,
            stream: null,
            audioChunks: [],

            async start() {
                if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia || typeof MediaRecorder === "undefined") {
                    return { ok: false, error: "unsupported" };
                }
                try {
                    this.dispose();
                    const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
                    this.stream = stream;
                    this.audioChunks = [];
                    this.mediaRecorder = new MediaRecorder(stream);
                    this.mediaRecorder.ondataavailable = e => {
                        if (e.data && e.data.size > 0) this.audioChunks.push(e.data);
                    };
                    this.mediaRecorder.start();
                    return { ok: true, error: null };
                } catch (err) {
                    this.dispose();
                    return { ok: false, error: (err && err.name) ? err.name : "denied" };
                }
            },

            stop() {
                return new Promise(resolve => {
                    if (!this.mediaRecorder || this.mediaRecorder.state === "inactive") {
                        this.dispose();
                        resolve(null);
                        return;
                    }
                    const mr = this.mediaRecorder;
                    mr.onstop = () => {
                        try {
                            const blob = new Blob(this.audioChunks, { type: "audio/webm" });
                            const url = URL.createObjectURL(blob);
                            this.dispose();
                            resolve(url);
                        } catch {
                            this.dispose();
                            resolve(null);
                        }
                    };
                    mr.stop();
                });
            },

            revokeUrl(url) {
                try {
                    if (url) URL.revokeObjectURL(url);
                } catch { }
            },

            dispose() {
                try {
                    if (this.mediaRecorder && this.mediaRecorder.state !== "inactive") {
                        this.mediaRecorder.onstop = null;
                        this.mediaRecorder.stop();
                    }
                } catch { }
                try {
                    if (this.stream) {
                        this.stream.getTracks().forEach(t => t.stop());
                    }
                } catch { }
                this.mediaRecorder = null;
                this.stream = null;
                this.audioChunks = [];
            }
        },

        dispose() {
            stopInternal(false);
            if ("speechSynthesis" in window) {
                window.speechSynthesis.onvoiceschanged = null;
            }
            dotNetRef = null;
            items = [];
            queue = [];
        }
    };
})();
