package net.frostalerts.app.ui.home

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentType
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import net.frostalerts.app.R
import net.frostalerts.app.ui.common.BackButton
import net.frostalerts.app.ui.common.errorMessage
import net.frostalerts.app.ui.theme.FrostAlertTheme

/** Signup form (spec 6.2, screen 7): city, zip code, country, temperature unit. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SignUpScreen(
    state: SignUpState,
    email: String,
    onCityChange: (String) -> Unit,
    onZipCodeChange: (String) -> Unit,
    onCountryChange: (String) -> Unit,
    onFahrenheitChange: (Boolean) -> Unit,
    onSubmit: () -> Unit,
    onBack: () -> Unit,
) {
    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text(stringResource(R.string.sign_up_title), Modifier.semantics { heading() }) },
                navigationIcon = { BackButton(onBack) },
            )
        },
    ) { padding ->
        Column(
            modifier = Modifier
                .padding(padding)
                .imePadding()
                .verticalScroll(rememberScrollState())
                .padding(horizontal = 24.dp, vertical = 16.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp),
        ) {
            Text(stringResource(R.string.sign_up_body, email), style = MaterialTheme.typography.bodyLarge)

            OutlinedTextField(
                value = state.city,
                onValueChange = onCityChange,
                label = { Text(stringResource(R.string.sign_up_city)) },
                singleLine = true,
                isError = state.cityMissing,
                supportingText = if (state.cityMissing) {
                    { Text(stringResource(R.string.sign_up_required)) }
                } else null,
                keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Words, imeAction = ImeAction.Next),
                modifier = Modifier
                    .fillMaxWidth()
                    .semantics { contentType = ContentType.AddressLocality },
            )
            OutlinedTextField(
                value = state.zipCode,
                onValueChange = onZipCodeChange,
                label = { Text(stringResource(R.string.sign_up_zip_code)) },
                singleLine = true,
                keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Characters, imeAction = ImeAction.Next),
                modifier = Modifier
                    .fillMaxWidth()
                    .semantics { contentType = ContentType.PostalCode },
            )
            OutlinedTextField(
                value = state.country,
                onValueChange = onCountryChange,
                label = { Text(stringResource(R.string.sign_up_country)) },
                singleLine = true,
                isError = state.countryMissing,
                supportingText = if (state.countryMissing) {
                    { Text(stringResource(R.string.sign_up_required)) }
                } else null,
                keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Words, imeAction = ImeAction.Done),
                keyboardActions = KeyboardActions(onDone = { onSubmit() }),
                modifier = Modifier
                    .fillMaxWidth()
                    .semantics { contentType = ContentType.AddressCountry },
            )

            Text(stringResource(R.string.sign_up_unit), style = MaterialTheme.typography.titleSmall)
            Column(Modifier.selectableGroup()) {
                UnitOption(stringResource(R.string.sign_up_celsius), selected = !state.fahrenheit) { onFahrenheitChange(false) }
                UnitOption(stringResource(R.string.sign_up_fahrenheit), selected = state.fahrenheit) { onFahrenheitChange(true) }
            }

            state.error?.let { Text(errorMessage(it), color = MaterialTheme.colorScheme.error) }

            Button(onClick = onSubmit, enabled = !state.busy, modifier = Modifier.fillMaxWidth()) {
                Text(stringResource(R.string.sign_up_submit))
            }
            Text(stringResource(R.string.sign_up_validation_note), style = MaterialTheme.typography.bodySmall)
        }
    }
}

@Composable
private fun UnitOption(label: String, selected: Boolean, onClick: () -> Unit) {
    Row(
        verticalAlignment = Alignment.CenterVertically,
        modifier = Modifier
            .fillMaxWidth()
            .selectable(selected = selected, role = Role.RadioButton, onClick = onClick)
            .padding(vertical = 4.dp),
    ) {
        RadioButton(selected = selected, onClick = null)
        Text(label, style = MaterialTheme.typography.bodyLarge, modifier = Modifier.padding(start = 8.dp))
    }
}

@Preview
@Composable
private fun SignUpPreview() {
    FrostAlertTheme {
        SignUpScreen(
            state = SignUpState(city = "Nantes", country = "France", showErrors = true),
            email = "user@example.com",
            onCityChange = {},
            onZipCodeChange = {},
            onCountryChange = {},
            onFahrenheitChange = {},
            onSubmit = {},
            onBack = {},
        )
    }
}
