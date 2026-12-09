#import <UIKit/UIKit.h>
#import "UnityInterface.h"

static NSDate *PickerDate(NSCalendar *calendar, int value) {
    return [calendar dateWithEra:1 year:value / 10000 month:value / 100 % 100 day:value % 100
                            hour:0 minute:0 second:0 nanosecond:0];
}

static void SendDate(NSString *receiver, int request, NSString *value) {
    NSString *response = [NSString stringWithFormat:@"%d:%@", request, value];
    UnitySendMessage(receiver.UTF8String, "OnNativeRaceDatePicked", response.UTF8String);
}

@interface ErnyRaceDateSheet : UIViewController
@property(nonatomic, strong) UIDatePicker *picker;
@property(nonatomic, copy) NSString *receiver;
@property(nonatomic) int request;
@end

@implementation ErnyRaceDateSheet
- (void)viewDidLoad {
    [super viewDidLoad];
    self.view.backgroundColor = UIColor.systemBackgroundColor;
    self.navigationItem.leftBarButtonItem = [[UIBarButtonItem alloc]
        initWithBarButtonSystemItem:UIBarButtonSystemItemCancel target:self action:@selector(cancelDate)];
    self.navigationItem.rightBarButtonItems = @[
        [[UIBarButtonItem alloc] initWithBarButtonSystemItem:UIBarButtonSystemItemDone
                                                   target:self action:@selector(confirmDate)],
        [[UIBarButtonItem alloc] initWithTitle:@"Clear" style:UIBarButtonItemStylePlain
                                        target:self action:@selector(clearDate)]
    ];

    self.picker.translatesAutoresizingMaskIntoConstraints = NO;
    [self.view addSubview:self.picker];
    UILayoutGuide *safe = self.view.safeAreaLayoutGuide;
    [NSLayoutConstraint activateConstraints:@[
        [self.picker.topAnchor constraintEqualToAnchor:safe.topAnchor constant:8],
        [self.picker.centerXAnchor constraintEqualToAnchor:safe.centerXAnchor],
        [self.picker.leadingAnchor constraintGreaterThanOrEqualToAnchor:safe.leadingAnchor],
        [self.picker.trailingAnchor constraintLessThanOrEqualToAnchor:safe.trailingAnchor]
    ]];
}

- (void)finish:(NSString *)value {
    NSString *receiver = self.receiver;
    int request = self.request;
    [self dismissViewControllerAnimated:YES completion:^{ SendDate(receiver, request, value); }];
}

- (void)cancelDate { [self finish:@"cancel"]; }
- (void)clearDate { [self finish:@"clear"]; }
- (void)confirmDate {
    NSDateComponents *date = [self.picker.calendar components:NSCalendarUnitYear | NSCalendarUnitMonth | NSCalendarUnitDay
                                                   fromDate:self.picker.date];
    [self finish:[NSString stringWithFormat:@"%04ld%02ld%02ld", (long)date.year, (long)date.month, (long)date.day]];
}
@end

extern "C" void ErnyOpenRaceDatePicker(const char *receiverName, int request, int from, int initial, int min, int max) {
    NSString *receiver = [NSString stringWithUTF8String:receiverName];
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController *presenter = UnityGetGLViewController();
        if (!presenter.viewIfLoaded.window || presenter.presentedViewController) {
            SendDate(receiver, request, @"unavailable");
            return;
        }

        NSCalendar *calendar = [[NSCalendar alloc] initWithCalendarIdentifier:NSCalendarIdentifierGregorian];
        calendar.timeZone = [NSTimeZone timeZoneForSecondsFromGMT:0];
        UIDatePicker *picker = [UIDatePicker new];
        picker.datePickerMode = UIDatePickerModeDate;
        picker.preferredDatePickerStyle = UIDatePickerStyleInline;
        picker.calendar = calendar;
        picker.timeZone = calendar.timeZone;
        picker.minimumDate = PickerDate(calendar, min);
        picker.maximumDate = PickerDate(calendar, max);
        picker.date = PickerDate(calendar, initial);
        ErnyRaceDateSheet *sheet = [ErnyRaceDateSheet new];
        sheet.title = from ? @"From date" : @"To date";
        sheet.picker = picker;
        sheet.receiver = receiver;
        sheet.request = request;
        UINavigationController *form = [[UINavigationController alloc] initWithRootViewController:sheet];
        form.modalPresentationStyle = UIModalPresentationFormSheet;
        form.modalInPresentation = YES;
        form.preferredContentSize = CGSizeMake(380, 460);
        [presenter presentViewController:form animated:YES completion:nil];
    });
}
