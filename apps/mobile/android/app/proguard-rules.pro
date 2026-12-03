# R8 rules for the release build (M9).

# Razorpay checkout (razorpay_flutter). Rules from Razorpay's Android integration guide.
-keepattributes *Annotation*
-dontwarn com.razorpay.**
-keep class com.razorpay.** {*;}
-optimizations !method/inlining/
-keepclasseswithmembers class * {
  public void onPayment*(...);
}

# Crash reports must keep line numbers; the mapping file is uploaded privately, never shipped.
-keepattributes SourceFile,LineNumberTable
-renamesourcefileattribute SourceFile
