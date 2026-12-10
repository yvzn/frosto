# kotlinx.serialization and Retrofit ship their own consumer rules.
# Keep API models' serializers (generated companions).
-keepclassmembers @kotlinx.serialization.Serializable class net.frostalerts.app.** {
    *** Companion;
    kotlinx.serialization.KSerializer serializer(...);
}
