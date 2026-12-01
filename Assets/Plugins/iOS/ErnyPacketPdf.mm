#import <UIKit/UIKit.h>
#include <math.h>

extern "C" int ErnyRenderPacketPdf(const char *input, const char *output, int index) {
    @autoreleasepool {
        NSURL *url = [NSURL fileURLWithPath:[NSString stringWithUTF8String:input]];
        CGPDFDocumentRef pdf = CGPDFDocumentCreateWithURL((__bridge CFURLRef)url);
        if (!pdf) return 0;

        int count = (int)CGPDFDocumentGetNumberOfPages(pdf);
        CGPDFPageRef page = index >= 0 && index < count ? CGPDFDocumentGetPage(pdf, index + 1) : nullptr;
        if (!page) { CGPDFDocumentRelease(pdf); return 0; }
        CGRect box = CGPDFPageGetBoxRect(page, kCGPDFCropBox);
        int rotation = CGPDFPageGetRotationAngle(page);
        CGFloat width = (rotation % 180 == 0) ? box.size.width : box.size.height;
        CGFloat height = (rotation % 180 == 0) ? box.size.height : box.size.width;
        if (!(width > 0 && height > 0)) { CGPDFDocumentRelease(pdf); return 0; }
        CGFloat scale = 1600 / MAX(width, height);
        size_t pixelWidth = (size_t)MAX(1, round(width * scale));
        size_t pixelHeight = (size_t)MAX(1, round(height * scale));

        // Draw into pixel coordinates directly, without UIKit's point-space transform.
        CGColorSpaceRef colorSpace = CGColorSpaceCreateDeviceRGB();
        CGContextRef context = CGBitmapContextCreate(nullptr, pixelWidth, pixelHeight, 8, 0,
            colorSpace, kCGImageAlphaPremultipliedLast);
        CGColorSpaceRelease(colorSpace);
        if (!context) { CGPDFDocumentRelease(pdf); return 0; }
        CGRect bounds = CGRectMake(0, 0, pixelWidth, pixelHeight);
        CGContextSetRGBFillColor(context, 1, 1, 1, 1);
        CGContextFillRect(context, bounds);
        CGContextConcatCTM(context, CGPDFPageGetDrawingTransform(page, kCGPDFCropBox, bounds, 0, true));
        CGContextDrawPDFPage(context, page);
        CGImageRef image = CGBitmapContextCreateImage(context);
        CGContextRelease(context);
        CGPDFDocumentRelease(pdf);
        if (!image) return 0;
        NSData *png = UIImagePNGRepresentation([UIImage imageWithCGImage:image]);
        CGImageRelease(image);
        BOOL saved = [png writeToFile:[NSString stringWithUTF8String:output] atomically:YES];
        return saved ? count : 0;
    }
}
