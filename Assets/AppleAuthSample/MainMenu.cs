using AppleAuth;
using AppleAuth.Enums;
using AppleAuth.Extensions;
using AppleAuth.Interfaces;
using AppleAuth.Native;
using Firebase.Auth;
using System.Text;
using UnityEngine;

namespace AppleAuthSample
{
    public class MainMenu : MonoBehaviour
    {

        public static MainMenu instance;

        private const string AppleUserIdKey = "AppleUserId";
        private const string AppleIdentityTokenKey = "ErnyAppleIdentityToken";
        private const string AppleLoginBackendKey = "ErnyAppleLoginBackend";
        
        public IAppleAuthManager _appleAuthManager;

        public LoginMenuHandler LoginMenu;
        public GameMenuHandler GameMenu;
        public ApiRequestGenerator ApiRequestGenerator;

        string yourIdToken = "\"eyJraWQiOiJTZjJsRnF3a3BYIiwiYWxnIjoiUlMyNTYifQ.eyJpc3MiOiJodHRwczovL2FwcGxlaWQuYXBwbGUuY29tIiwiYXVkIjoiY29tLkVseXRyYVN0dWRpb3MuQmxpbmdhciIsImV4cCI6MTc1NDE0MjkzMCwiaWF0IjoxNzU0MDU2NTMwLCJzdWIiOiIwMDE0OTQuMTc1OThjZTE1OTlhNGQ0NTljMjJjOGI3YmY0YWEyYjkuMTMwOCIsImNfaGFzaCI6IldSY2gtTktQcEJUUUpnZDJxYVcxN1EiLCJlbWFpbCI6ImQyd2Rjcjc2cjdAcHJpdmF0ZXJlbGF5LmFwcGxlaWQuY29tIiwiZW1haWxfdmVyaWZpZWQiOnRydWUsImlzX3ByaXZhdGVfZW1haWwiOnRydWUsImF1dGhfdGltZSI6MTc1NDA1NjUzMCwibm9uY2Vfc3VwcG9ydGVkIjp0cnVlfQ.T3re4LJjD3xR-bR4AHwG3Sd5RHY5Ej8PfDlAZOA6plaoqIGl_ol-sYfjWN1vO3KiPNlNq8bCg6wGu9-uv-rlvKrMd2yNzdq8rfD4NVHjFY6n60o_CulTGLKWmQ42pj-49KdI9W3_JOLzB8RmIYK8JaCsDSbS0tSk7n5f71T9zqWQszB8X451YyZOaHtRzt0ZLo0wkuhj3MOMcA3FyXqAF1fBrT08aJ08dRx5mzlqoLQpFZnNE6pSKpb9thWU8eFA09OvXXv4EYtec2sdO44gYgW43BTDMJcH6faSpEcjtGqJ7AisUB7-ufa8SZcIoi51JfUH1y0rcmTrEYQuytAexA\"";

        public string userEmail;
        public string AppleIdTokenData;

        private void Awake()
        {
            instance = this;
        }


        public void IfChechInitialize()
        {
            // If the current platform is supported
            if (AppleAuthManager.IsCurrentPlatformSupported)
            {
                // Creates a default JSON deserializer, to transform JSON Native responses to C# instances
                var deserializer = new PayloadDeserializer();
                // Creates an Apple Authentication manager with the deserializer
                this._appleAuthManager ??= new AppleAuthManager(deserializer);
            }
        }

        private void Update()
        {
            // Updates the AppleAuthManager instance to execute
            // pending callbacks inside Unity's execution loop
            if (this._appleAuthManager != null)
            {
                this._appleAuthManager.Update();
            }

            this.LoginMenu.UpdateLoadingMessage(Time.deltaTime);
        }

        public void SignInWithAppleButtonPressed()
        {
            IfChechInitialize();
            if (_appleAuthManager != null)
                this.SignInWithApple();

        }

        private void InitializeLoginMenu()
        {
            this.LoginMenu.SetVisible(visible: true);
            //this.GameMenu.SetVisible(visible: false);
            
            // Check if the current platform supports Sign In With Apple
            if (this._appleAuthManager == null)
            {
                this.SetupLoginMenuForUnsupportedPlatform();
                return;
            }
            
            // If at any point we receive a credentials revoked notification, we delete the stored User ID, and go back to login
            this._appleAuthManager.SetCredentialsRevokedCallback(result =>
            {
                Debug.Log("Received revoked callback " + result);
              //  this.SetupLoginMenuForSignInWithApple();
              //  PlayerPrefs.DeleteKey(AppleUserIdKey);
            });

            // If we have an Apple User Id available, get the credential status for it
            if (PlayerPrefs.HasKey(AppleUserIdKey))
            {
                var storedAppleUserId = PlayerPrefs.GetString(AppleUserIdKey);
                this.SetupLoginMenuForCheckingCredentials();
                this.CheckCredentialStatusForUserId(storedAppleUserId);
            }
            // If we do not have an stored Apple User Id, attempt a quick login
            else
            {
                this.SetupLoginMenuForQuickLoginAttempt();
                //this.AttemptQuickLogin();
            }
        }

        private void SetupLoginMenuForUnsupportedPlatform()
        {
            this.LoginMenu.SetVisible(visible: true);
            this.GameMenu.SetVisible(visible: false);
            this.LoginMenu.SetSignInWithAppleButton(visible: false, enabled: false);
            this.LoginMenu.SetLoadingMessage(visible: true, message: "Unsupported platform");
        }
        
        private void SetupLoginMenuForSignInWithApple()
        {
            this.LoginMenu.SetVisible(visible: true);
            this.GameMenu.SetVisible(visible: false);
            this.LoginMenu.SetSignInWithAppleButton(visible: true, enabled: true);
            this.LoginMenu.SetLoadingMessage(visible: false, message: string.Empty);
        }
        
        private void SetupLoginMenuForCheckingCredentials()
        {
            this.LoginMenu.SetVisible(visible: true);
            this.GameMenu.SetVisible(visible: false);
            this.LoginMenu.SetSignInWithAppleButton(visible: true, enabled: false);
            this.LoginMenu.SetLoadingMessage(visible: true, message: "Checking Apple Credentials");
        }
        
        private void SetupLoginMenuForQuickLoginAttempt()
        {
            this.LoginMenu.SetVisible(visible: true);
            this.GameMenu.SetVisible(visible: false);
            this.LoginMenu.SetSignInWithAppleButton(visible: true, enabled: false);
            this.LoginMenu.SetLoadingMessage(visible: true, message: "Attempting Quick Login");
        }
        
        private void SetupLoginMenuForAppleSignIn()
        {
            this.LoginMenu.SetVisible(visible: true);
            this.GameMenu.SetVisible(visible: false);
            this.LoginMenu.SetSignInWithAppleButton(visible: true, enabled: false);
            this.LoginMenu.SetLoadingMessage(visible: true, message: "Signing In with Apple");
        }
        
        public void SetupGameMenu(string appleUserId, ICredential credential)
        {
            this.LoginMenu.SetVisible(visible: false);
            this.GameMenu.SetVisible(visible: true);
           this.GameMenu.SetupAppleData(appleUserId, credential);
        }

        public void CheckCredentialStatusForUserId(string appleUserId)
        {
            // If there is an apple ID available, we should check the credential state
            this._appleAuthManager.GetCredentialState(
                appleUserId,
                state =>
                {
                    switch (state)
                    {
                        // If it's authorized, login with that user id
                        case CredentialState.Authorized:
                            this.SetupGameMenu(appleUserId, null);
                            return;
                        
                        // If it was revoked, or not found, we need a new sign in with apple attempt
                        // Discard previous apple user id
                        case CredentialState.Revoked:
                        case CredentialState.NotFound:
                            this.SetupLoginMenuForSignInWithApple();
                            PlayerPrefs.DeleteKey(AppleUserIdKey);
                            return;
                    }
                },
                error =>
                {
                    var authorizationErrorCode = error.GetAuthorizationErrorCode();
                    Debug.LogWarning("Error while trying to get credential state " + authorizationErrorCode.ToString() + " " + error.ToString());
                    this.SetupLoginMenuForSignInWithApple();
                });
        }
        
        public void AttemptQuickLogin()
        {
            var quickLoginArgs = new AppleAuthQuickLoginArgs();
            
            // Quick login should succeed if the credential was authorized before and not revoked
            this._appleAuthManager.QuickLogin(
                quickLoginArgs,
                credential =>
                {
                    // If it's an Apple credential, save the user ID, for later logins
                    var appleIdCredential = credential as IAppleIDCredential;
                    if (appleIdCredential != null)
                    {
                        PlayerPrefs.SetString(AppleUserIdKey, credential.User);    
                    }

                    this.SetupGameMenu(credential.User, credential);
                },
                error =>
                {
                    // If Quick Login fails, we should show the normal sign in with apple menu, to allow for a normal Sign In with apple
                    var authorizationErrorCode = error.GetAuthorizationErrorCode();
                    Debug.LogWarning("Quick Login Failed " + authorizationErrorCode.ToString() + " " + error.ToString());
                    this.SetupLoginMenuForSignInWithApple();
                });
        }
        
        private void SignInWithApple()
        {
            var loginArgs = new AppleAuthLoginArgs(LoginOptions.IncludeEmail | LoginOptions.IncludeFullName);

            this._appleAuthManager.LoginWithAppleId(
                loginArgs,
                credential =>
                {
                    if (credential is not IAppleIDCredential appleCredential ||
                        appleCredential.IdentityToken == null || appleCredential.IdentityToken.Length == 0)
                    {
                        ApiRequestGenerator.ShowLoginError("Couldn't get your Apple sign-in information. Please try again.");
                        return;
                    }

                    PlayerPrefs.SetString(AppleUserIdKey, appleCredential.User);
                    userEmail = appleCredential.Email;
                    AppleIdTokenData = Encoding.UTF8.GetString(appleCredential.IdentityToken);
                    ApiRequestGenerator.LoginWithApple(AppleIdTokenData);
                },
                error =>
                {
                    var authorizationErrorCode = error.GetAuthorizationErrorCode();
                    Debug.LogWarning("Sign in with Apple failed " + authorizationErrorCode.ToString() + " " + error.ToString());
                    this.SetupLoginMenuForSignInWithApple();
                });
        }


        public void GetAppleIdTokenOnly()
        {
            AppleIdTokenData = PlayerPrefs.GetString(AppleIdentityTokenKey);
            if (string.IsNullOrWhiteSpace(AppleIdTokenData) ||
                PlayerPrefs.GetString(AppleLoginBackendKey) != ApiRequestGenerator.baseurl)
            {
                ApiRequestGenerator.ShowLoginError("Please sign in with Apple again to continue.");
                return;
            }

            ApiRequestGenerator.LoginWithApple(AppleIdTokenData);
        }

        internal void RememberAppleLogin(string idToken)
        {
            PlayerPrefs.SetString(AppleIdentityTokenKey, idToken);
            PlayerPrefs.SetString(AppleLoginBackendKey, ApiRequestGenerator.baseurl);
        }



        public void LogoutFromApple()
        {
            // 1. Clear stored Apple credentials
            if (PlayerPrefs.HasKey(AppleUserIdKey))
            {
                PlayerPrefs.DeleteKey(AppleUserIdKey);
            }
            PlayerPrefs.DeleteKey(AppleIdentityTokenKey);
            PlayerPrefs.DeleteKey(AppleLoginBackendKey);

            // 2. Reset UI back to login
            this.SetupLoginMenuForSignInWithApple();
            this.LoginMenu.SetVisible(true);
            this.GameMenu.SetVisible(false);

            Debug.Log("User logged out from Apple Sign In (local data cleared).");
        }

    }
}
