window.speechInterop = {
    recognizer: null,
    mediaRecorder: null,
    mediaStream: null,
    audioChunks: [],

    startSpeechRecognition: async function (dotnetHelper, token, region) {
        if (this.recognizer) {
            console.warn("Speech recognizer is already running.");
            return;
        }

        this.audioChunks = [];

        try {
            if (typeof SpeechSDK === 'undefined') {
                console.error("SpeechSDK is not defined. Make sure the CDN script is loaded in index.html.");
                dotnetHelper.invokeMethodAsync("OnSpeechError", "Speech SDK is not loaded.");
                return;
            }

            // 1. Start local recording using MediaRecorder
            try {
                this.mediaStream = await navigator.mediaDevices.getUserMedia({ audio: true });
                this.mediaRecorder = new MediaRecorder(this.mediaStream);
                this.mediaRecorder.ondataavailable = (event) => {
                    if (event.data && event.data.size > 0) {
                        this.audioChunks.push(event.data);
                    }
                };
                this.mediaRecorder.start(250); // slice chunks every 250ms
                console.log("Local MediaRecorder started.");
            } catch (mediaError) {
                console.error("Could not start local MediaRecorder:", mediaError);
                dotnetHelper.invokeMethodAsync("OnSpeechError", "Microphone access denied or unavailable: " + mediaError.message);
                return;
            }

            // 2. Start Azure Speech Recognizer
            const speechConfig = SpeechSDK.SpeechConfig.fromAuthorizationToken(token, region);
            speechConfig.speechRecognitionLanguage = "en-US";

            const audioConfig = SpeechSDK.AudioConfig.fromDefaultMicrophoneInput();
            this.recognizer = new SpeechSDK.SpeechRecognizer(speechConfig, audioConfig);

            this.recognizer.recognizing = (s, e) => {
                if (e.result.reason === SpeechSDK.ResultReason.RecognizingSpeech) {
                    dotnetHelper.invokeMethodAsync("OnSpeechRecognizing", e.result.text);
                }
            };

            this.recognizer.recognized = (s, e) => {
                if (e.result.reason === SpeechSDK.ResultReason.RecognizedSpeech && e.result.text) {
                    dotnetHelper.invokeMethodAsync("OnSpeechRecognized", e.result.text);
                }
            };

            this.recognizer.canceled = (s, e) => {
                let errorDetails = e.errorDetails || "Unknown error";
                console.error("Speech recognition canceled:", e.reason, errorDetails);
                dotnetHelper.invokeMethodAsync("OnSpeechError", `Canceled: ${e.reason}. Details: ${errorDetails}`);
            };

            this.recognizer.sessionStopped = (s, e) => {
                console.log("Speech session stopped.");
                this.handleStopSequence(dotnetHelper);
            };

            this.recognizer.startContinuousRecognitionAsync(
                () => {
                    console.log("Speech recognition started successfully.");
                    dotnetHelper.invokeMethodAsync("OnSpeechStarted");
                },
                (err) => {
                    console.error("Failed to start speech recognition:", err);
                    dotnetHelper.invokeMethodAsync("OnSpeechError", "Failed to start recording: " + err);
                    this.cleanupMediaRecorder();
                }
            );
        } catch (ex) {
            console.error("Error setting up speech recognition:", ex);
            dotnetHelper.invokeMethodAsync("OnSpeechError", ex.toString());
            this.cleanupMediaRecorder();
        }
    },

    stopSpeechRecognition: function () {
        if (!this.recognizer) {
            return;
        }

        try {
            this.recognizer.stopContinuousRecognitionAsync(
                () => {
                    this.recognizer.close();
                    this.recognizer = null;
                },
                (err) => {
                    console.error("Error stopping recognizer:", err);
                    this.recognizer = null;
                }
            );
        } catch (ex) {
            console.error("Error disposing recognizer:", ex);
            this.recognizer = null;
        }
    },

    handleStopSequence: function (dotnetHelper) {
        if (this.mediaRecorder && this.mediaRecorder.state !== "inactive") {
            this.mediaRecorder.onstop = () => {
                const blob = new Blob(this.audioChunks, { type: 'audio/webm' });
                const audioUrl = URL.createObjectURL(blob);
                console.log("Local audio recording compiled:", audioUrl);
                dotnetHelper.invokeMethodAsync("OnSpeechStopped", audioUrl);
                this.cleanupMediaRecorder();
            };
            this.mediaRecorder.stop();
        } else {
            dotnetHelper.invokeMethodAsync("OnSpeechStopped", null);
            this.cleanupMediaRecorder();
        }
    },

    cleanupMediaRecorder: function () {
        if (this.mediaStream) {
            this.mediaStream.getTracks().forEach(track => track.stop());
            this.mediaStream = null;
        }
        this.mediaRecorder = null;
    }
};
