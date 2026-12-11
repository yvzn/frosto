plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
}

android {
    namespace = "net.frostalerts.app"
    compileSdk = 37

    defaultConfig {
        applicationId = "net.frostalerts.app"
        minSdk = 24
        targetSdk = 36
        // Play refuses a versionCode it has already received: the pipeline passes a growing number (README, Pipeline)
        versionCode = providers.gradleProperty("frostalert.versionCode").orNull?.toInt() ?: 1
        versionName = "0.1.0"

        val apiBaseUrl = providers.gradleProperty("frostalert.apiBaseUrl").get()
        require(apiBaseUrl.endsWith("/")) { "frostalert.apiBaseUrl must end with /" }
        buildConfigField("String", "API_BASE_URL", "\"$apiBaseUrl\"")
    }

    // Upload key for Google Play (Play App Signing re-signs with the app key). Read from environment variables,
    // never from the repository: without ANDROID_KEYSTORE_PATH the release build stays unsigned (README, Pipeline).
    val keystorePath = providers.environmentVariable("ANDROID_KEYSTORE_PATH").orNull
    val uploadSigning = keystorePath?.let { path ->
        signingConfigs.create("upload") {
            storeFile = file(path)
            storePassword = providers.environmentVariable("ANDROID_KEYSTORE_PASSWORD").get()
            keyAlias = providers.environmentVariable("ANDROID_KEY_ALIAS").get()
            keyPassword = providers.environmentVariable("ANDROID_KEY_PASSWORD").get()
        }
    }

    buildTypes {
        debug {
            applicationIdSuffix = ".debug"
        }
        release {
            signingConfig = uploadSigning
            isMinifyEnabled = true
            isShrinkResources = true
            ndk {
                debugSymbolLevel = "FULL"
            }
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
        }
    }

    compileOptions {
        isCoreLibraryDesugaringEnabled = true
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    buildFeatures {
        compose = true
        buildConfig = true
    }

    androidResources {
        // Builds res/xml/_generated_res_locale_config.xml for the per-app language setting (spec 6.5)
        generateLocaleConfig = true
    }
}

dependencies {
    coreLibraryDesugaring(libs.desugar.jdk.libs)

    implementation(libs.androidx.activity.compose)
    implementation(libs.androidx.appcompat)
    implementation(libs.androidx.lifecycle.runtime.compose)
    implementation(libs.androidx.lifecycle.viewmodel.compose)
    implementation(libs.androidx.navigation.compose)
    implementation(libs.androidx.datastore.preferences)

    implementation(platform(libs.compose.bom))
    implementation(libs.compose.ui)
    implementation(libs.compose.material3)
    implementation(libs.compose.ui.tooling.preview)
    debugImplementation(libs.compose.ui.tooling)

    implementation(libs.kotlinx.serialization.json)
    implementation(libs.okhttp)
    implementation(libs.retrofit)
    implementation(libs.retrofit.kotlinx.serialization)

    testImplementation(libs.junit)
}
