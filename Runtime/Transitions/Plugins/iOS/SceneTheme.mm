#import <UIKit/UIKit.h>
#import "UnityAppController.h"

extern "C" bool RiseOnSceneIsDark(void) {
    return UnityGetGLViewController().traitCollection.userInterfaceStyle == UIUserInterfaceStyleDark;
}