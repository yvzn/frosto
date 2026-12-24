import com.google.gms.googleservices.GoogleServicesPlugin.MissingGoogleServicesStrategy

plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.google.services)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
}

// Optional for debug builds, required for release builds (checked below)
val cloudProjectNumber = providers.gradleProperty("frostalert.cloudProjectNumber").orNull?.let {
    requireNotNull(it.toLongOrNull()?.takeIf { number -> number > 0 }) { "frostalert.cloudProjectNumber must be a positive number" }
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
        versionName = "0.5.0"

        val apiBaseUrl = providers.gradleProperty("frostalert.apiBaseUrl").get()
        require(apiBaseUrl.endsWith("/")) { "frostalert.apiBaseUrl must end with /" }
        buildConfigField("String", "API_BASE_URL", "\"$apiBaseUrl\"")
        // Listing opened by the update screen: the Play Store package, without the suffix of the debug build
        buildConfigField("String", "STORE_PACKAGE", "\"$applicationId\"")

        // Google Cloud project linked to the app in Play Console, for Play Integrity (spec 4.5). Not a secret.
        // Release builds only: debug builds do not send integrity tokens (README, Play Integrity)
        buildConfigField("long", "CLOUD_PROJECT_NUMBER", "${cloudProjectNumber ?: 0L}L")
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

// A release build without the project number would be refused by mobile-api once Play Integrity is on
tasks.matching { it.name == "preReleaseBuild" }.configureEach {
    val hasCloudProjectNumber = cloudProjectNumber != null
    doFirst {
        require(hasCloudProjectNumber) { "Release builds need -Pfrostalert.cloudProjectNumber (README, Play Integrity)" }
    }
}

googleServices {
    // Without google-services.json the app still builds and runs, but without push (README, Push notifications)
    missingGoogleServicesStrategy = MissingGoogleServicesStrategy.WARN
}

dependencies {
    coreLibraryDesugaring(libs.desugar.jdk.libs)

    implementation(libs.androidx.activity.compose)
    implementation(libs.androidx.appcompat)
    implementation(libs.androidx.lifecycle.runtime.compose)
    implementation(libs.androidx.lifecycle.viewmodel.compose)
    implementation(libs.androidx.navigation.compose)
    implementation(libs.androidx.datastore.preferences)
    implementation(libs.androidx.work.runtime)

    implementation(platform(libs.compose.bom))
    implementation(libs.compose.ui)
    implementation(libs.compose.material3)
    implementation(libs.compose.ui.tooling.preview)
    debugImplementation(libs.compose.ui.tooling)

    implementation(platform(libs.firebase.bom))
    implementation(libs.firebase.messaging)

    implementation(libs.play.integrity)

    implementation(libs.kotlinx.serialization.json)
    implementation(libs.okhttp)
    implementation(libs.retrofit)
    implementation(libs.retrofit.kotlinx.serialization)

    testImplementation(libs.junit)
}
