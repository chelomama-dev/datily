# Add project specific ProGuard rules here.
-keepattributes *Annotation*, InnerClasses
-dontnote kotlinx.serialization.AnnotationsKt
-keepclassmembers class kotlinx.serialization.json.** {
    *** Companion;
}
-keepclasseswithmembers class kotlinx.serialization.json.** {
    kotlinx.serialization.KSerializer serializer(...);
}
-keep,includedescriptorclasses class com.datily.mobile.data.**$$serializer { *; }
-keepclassmembers class com.datily.mobile.data.** {
    *** Companion;
}
-keepclasseswithmembers class com.datily.mobile.data.** {
    kotlinx.serialization.KSerializer serializer(...);
}
