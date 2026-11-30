#import <Speech/Speech.h>
#import <AVFoundation/AVFoundation.h>
#import <UIKit/UIKit.h>
extern "C" void UnitySendMessage(const char *, const char *, const char *);

static AVAudioEngine *probeEngine;
static SFSpeechRecognizer *probeVi, *probeEn;
static SFSpeechAudioBufferRecognitionRequest *requestVi, *requestEn;
static SFSpeechRecognitionTask *taskVi, *taskEn;
static NSString *probeObject, *probeCallback;
static BOOL probeStarting, probeRunning, probeStopping;
static BOOL viDone, enDone;
static int64_t activeTurn;
static AVAudioSessionCategory savedCategory;
static AVAudioSessionMode savedMode;
static AVAudioSessionCategoryOptions savedOptions;
static BOOL SupportsOnDevice(SFSpeechRecognizer *recognizer) {
    if (@available(iOS 13.0, *)) return recognizer.supportsOnDeviceRecognition;
    return NO;
}

static void ProbeSend(NSString *kind, NSDictionary *fields) {
    NSMutableDictionary *payload = [NSMutableDictionary dictionaryWithDictionary:fields ?: @{}];
    payload[@"kind"] = kind ?: @"event";
    payload[@"turn"] = @(activeTurn);
    NSData *data = [NSJSONSerialization dataWithJSONObject:payload options:0 error:nil];
    if (!data) return;
    NSString *json = [[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding];
    NSString *object = [probeObject copy], *callback = [probeCallback copy];
    dispatch_async(dispatch_get_main_queue(), ^{ UnitySendMessage(object.UTF8String, callback.UTF8String, json.UTF8String); });
}

static void CleanupAudio(BOOL cancelTasks) {
    if (probeEngine) {
        if (probeEngine.inputNode) [probeEngine.inputNode removeTapOnBus:0];
        [probeEngine stop];
    }
    if (cancelTasks) { [taskVi cancel]; [taskEn cancel]; }
    AVAudioSession *session = AVAudioSession.sharedInstance;
    [session setActive:NO withOptions:AVAudioSessionSetActiveOptionNotifyOthersOnDeactivation error:nil];
    [session setCategory:savedCategory mode:savedMode options:savedOptions error:nil];
    probeEngine = nil; requestVi = nil; requestEn = nil; taskVi = nil; taskEn = nil;
    probeRunning = NO; probeStopping = NO;
}

static void FinishIfReady(void) {
    if (!probeStopping || !viDone || !enDone) return;
    CleanupAudio(YES);
    ProbeSend(@"finished", @{});
}

static void MarkLocaleError(NSString *locale, NSError *error) {
    if ([locale isEqualToString:@"vi-VN"]) { if (viDone) return; viDone = YES; }
    else { if (enDone) return; enDone = YES; }
    ProbeSend(@"localeError", @{@"locale": locale, @"message": error.localizedDescription ?: @"Không nhận diện được lượt nói này."});
    FinishIfReady();
}

static void SendResult(NSString *locale, SFSpeechRecognitionResult *result, BOOL supportsOnDevice) {
    if (!result) return;
    NSMutableString *text = [NSMutableString string];
    double total = 0; NSUInteger count = 0;
    for (SFTranscriptionSegment *segment in result.bestTranscription.segments) {
        if (text.length) [text appendString:@" "];
        [text appendString:segment.substring ?: @""];
        total += segment.confidence;
        count++;
    }
    BOOL isFinal = result.isFinal;
    ProbeSend(@"result", @{@"locale": locale, @"text": text,
                @"confidence": count ? @(total / count) : @0, @"hasConfidence": @(count > 0),
                @"final": @(isFinal), @"supportsOnDevice": @(supportsOnDevice),
                @"onDeviceRequested": @(supportsOnDevice)});
    if (isFinal) {
        if ([locale isEqualToString:@"vi-VN"]) viDone = YES; else enDone = YES;
        FinishIfReady();
    }
}

static void FailStart(NSString *message) {
    probeStarting = NO;
    ProbeSend(@"startError", @{@"message": message ?: @"Lỗi Speech không rõ"});
}

extern "C" void SpeechProbeStart(int64_t turn, const char *objectName, const char *callbackName) {
    dispatch_async(dispatch_get_main_queue(), ^{
        if (probeStarting || probeRunning || probeStopping) {
            activeTurn = turn;
            probeObject = [NSString stringWithUTF8String:objectName ?: ""];
            probeCallback = [NSString stringWithUTF8String:callbackName ?: "OnNativeEvent"];
            FailStart(@"Đang hoàn tất lượt trước; chờ một chút rồi thử lại.");
            return;
        }
        activeTurn = turn;
        probeObject = [NSString stringWithUTF8String:objectName ?: ""];
        probeCallback = [NSString stringWithUTF8String:callbackName ?: "OnNativeEvent"];
        probeStarting = YES; viDone = NO; enDone = NO;
        void (^permissionHandler)(BOOL) = ^(BOOL granted) {
            dispatch_async(dispatch_get_main_queue(), ^{
                if (!probeStarting || activeTurn != turn) return;
                if (!granted) { FailStart(@"Bạn chưa cho phép micro. Mở Cài đặt iPhone > quyền riêng tư của ứng dụng để bật Micro."); return; }
                [SFSpeechRecognizer requestAuthorization:^(SFSpeechRecognizerAuthorizationStatus auth) {
                    dispatch_async(dispatch_get_main_queue(), ^{
                        if (!probeStarting || activeTurn != turn) return;
                        if (auth != SFSpeechRecognizerAuthorizationStatusAuthorized) { FailStart(@"Bạn chưa cho phép Nhận diện giọng nói. Bật quyền trong Cài đặt iPhone."); return; }
                        probeVi = [[SFSpeechRecognizer alloc] initWithLocale:[NSLocale localeWithLocaleIdentifier:@"vi-VN"]];
                        probeEn = [[SFSpeechRecognizer alloc] initWithLocale:[NSLocale localeWithLocaleIdentifier:@"en-US"]];
                        if (!probeVi || !probeEn) { FailStart(@"Thiết bị không cung cấp một trong hai locale vi-VN/en-US."); return; }
                        NSString *viLocale = [probeVi.locale.localeIdentifier stringByReplacingOccurrencesOfString:@"_" withString:@"-"];
                        NSString *enLocale = [probeEn.locale.localeIdentifier stringByReplacingOccurrencesOfString:@"_" withString:@"-"];
                        if ([viLocale caseInsensitiveCompare:@"vi-VN"] != NSOrderedSame || [enLocale caseInsensitiveCompare:@"en-US"] != NSOrderedSame) { FailStart(@"iOS đã thay locale yêu cầu bằng locale khác; dừng thử để tránh kết luận sai."); return; }
                        if (!probeVi.isAvailable || !probeEn.isAvailable) { FailStart(@"Speech hiện không khả dụng cho một hoặc cả hai ngôn ngữ; kiểm tra mạng và thử lại."); return; }
                        NSError *error = nil;
                        AVAudioSession *session = AVAudioSession.sharedInstance;
                        savedCategory = session.category; savedMode = session.mode; savedOptions = session.categoryOptions;
                        if (![session setCategory:AVAudioSessionCategoryRecord mode:AVAudioSessionModeMeasurement options:0 error:&error] || ![session setActive:YES error:&error]) { CleanupAudio(NO); FailStart(error.localizedDescription); return; }
                        probeEngine = [[AVAudioEngine alloc] init];
                        AVAudioInputNode *input = probeEngine.inputNode;
                        AVAudioFormat *format = [input outputFormatForBus:0];
                        if (!input || !format || format.sampleRate <= 0 || format.channelCount == 0) { CleanupAudio(NO); FailStart(@"Micro chưa sẵn sàng hoặc chưa có định dạng âm thanh hợp lệ."); return; }
                        requestVi = [SFSpeechAudioBufferRecognitionRequest new]; requestEn = [SFSpeechAudioBufferRecognitionRequest new];
                        requestVi.shouldReportPartialResults = YES; requestEn.shouldReportPartialResults = YES;
                        requestVi.taskHint = SFSpeechRecognitionTaskHintDictation; requestEn.taskHint = SFSpeechRecognitionTaskHintDictation;
                        requestVi.requiresOnDeviceRecognition = SupportsOnDevice(probeVi);
                        requestEn.requiresOnDeviceRecognition = SupportsOnDevice(probeEn);
                        taskVi = [probeVi recognitionTaskWithRequest:requestVi resultHandler:^(SFSpeechRecognitionResult *r, NSError *e) {
                            dispatch_async(dispatch_get_main_queue(), ^{ if (activeTurn != turn || (!probeStarting && !probeRunning && !probeStopping)) return; if (r) SendResult(@"vi-VN", r, SupportsOnDevice(probeVi)); if (e) MarkLocaleError(@"vi-VN", e); });
                        }];
                        taskEn = [probeEn recognitionTaskWithRequest:requestEn resultHandler:^(SFSpeechRecognitionResult *r, NSError *e) {
                            dispatch_async(dispatch_get_main_queue(), ^{ if (activeTurn != turn || (!probeStarting && !probeRunning && !probeStopping)) return; if (r) SendResult(@"en-US", r, SupportsOnDevice(probeEn)); if (e) MarkLocaleError(@"en-US", e); });
                        }];
                        @try {
                            [input installTapOnBus:0 bufferSize:1024 format:format block:^(AVAudioPCMBuffer *buffer, AVAudioTime *when) { [requestVi appendAudioPCMBuffer:buffer]; [requestEn appendAudioPCMBuffer:buffer]; }];
                        } @catch (NSException *exception) {
                            CleanupAudio(YES); FailStart([NSString stringWithFormat:@"Không gắn được micro: %@", exception.reason ?: @"lỗi định dạng"]); return;
                        }
                        probeStarting = NO; probeRunning = YES;
                        if (![probeEngine startAndReturnError:&error]) { CleanupAudio(YES); FailStart(error.localizedDescription); return; }
                        ProbeSend(@"started", @{@"viSupportsOnDevice": @(SupportsOnDevice(probeVi)), @"enSupportsOnDevice": @(SupportsOnDevice(probeEn))});
                    });
                }];
            });
        };
        if (@available(iOS 17.0, *)) [AVAudioApplication requestRecordPermissionWithCompletionHandler:permissionHandler];
        else [AVAudioSession.sharedInstance requestRecordPermission:permissionHandler];
    });
}

extern "C" void SpeechProbeStop(int64_t turn) {
    dispatch_async(dispatch_get_main_queue(), ^{
        if (activeTurn != turn) return;
        if (probeStarting) { probeStarting = NO; ProbeSend(@"finished", @{}); return; }
        if (!probeRunning || probeStopping) return;
        probeRunning = NO; probeStopping = YES;
        [probeEngine.inputNode removeTapOnBus:0]; [probeEngine stop];
        [requestVi endAudio]; [requestEn endAudio];
        FinishIfReady();
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(8 * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{
            if (probeStopping && activeTurn == turn) {
                if (!viDone) { viDone = YES; ProbeSend(@"localeTimeout", @{@"locale": @"vi-VN", @"message": @"Hết thời gian chờ kết quả vi-VN."}); }
                if (!enDone) { enDone = YES; ProbeSend(@"localeTimeout", @{@"locale": @"en-US", @"message": @"Hết thời gian chờ kết quả en-US."}); }
                FinishIfReady();
            }
        });
    });
}
