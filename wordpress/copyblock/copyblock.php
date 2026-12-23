<?php
/**
 * Plugin Name: Copyblock
 * Description: Send selected page requests to the Copyblock visitor check running on your server.
 * Version: 0.1.0
 * Requires at least: 6.4
 * Requires PHP: 8.1
 * Update URI: false
 */

namespace Copyblock\WordPress;

defined( 'ABSPATH' ) || exit;

const OPTION = 'copyblock_page_ids';
const CHECK = '/_copyblock/check';
const SERVICE = 'http://127.0.0.1:7319/v1/check';
const COOKIE = '__Host-cb-reading';

function key_value(): string {
    $value = defined( 'COPYBLOCK_KEY' ) ? COPYBLOCK_KEY : getenv( 'COPYBLOCK_KEY' );
    return is_string( $value ) && preg_match( '/\A[0-9a-f]{64}\z/i', $value ) ? $value : '';
}

function setup_problems(): array {
    $errors = [];
    if ( is_multisite() || ! is_ssl() || ! str_starts_with( home_url( '/' ), 'https://' )
        || wp_parse_url( home_url( '/' ), PHP_URL_PATH ) !== '/' || ! get_option( 'permalink_structure' ) ) {
        $errors[] = 'Use a single WordPress site at the root of an HTTPS domain with pretty permalinks.';
    }
    if ( ! function_exists( 'curl_init' ) ) {
        $errors[] = 'Enable the PHP cURL extension.';
    }
    if ( ! key_value() ) {
        $errors[] = 'Configure COPYBLOCK_KEY on the server. Use the same key as the local Copyblock service.';
    }
    return $errors;
}

function no_cache(): void {
    nocache_headers();
    header_remove( 'ETag' );
    header_remove( 'Last-Modified' );
    header( 'Cache-Control: private, no-store' );
    header( 'CDN-Cache-Control: no-store' );
}

function stop( int $status = 503 ): never {
    no_cache();
    status_header( $status );
    header( 'Content-Type: text/plain; charset=utf-8' );
    if ( $_SERVER['REQUEST_METHOD'] !== 'HEAD' ) {
        echo $status === 503 ? 'The visitor check is unavailable. Please try again shortly.' : 'Invalid request.';
    }
    exit;
}

// Read the exact form fields before PHP can collapse duplicate names.
function answer(): array {
    $type = trim( explode( ';', $_SERVER['CONTENT_TYPE'] ?? '' )[0] );
    if ( strcasecmp( $type, 'application/x-www-form-urlencoded' ) !== 0
        || (int) ( $_SERVER['CONTENT_LENGTH'] ?? 0 ) > 256 ) {
        stop( 400 );
    }
    $body = file_get_contents( 'php://input', false, null, 0, 257 );
    if ( $body === false || strlen( $body ) > 256 ) {
        stop( 400 );
    }
    $values = [];
    foreach ( explode( '&', $body ) as $pair ) {
        [ $name, $value ] = array_pad( explode( '=', $pair, 2 ), 2, null );
        if ( ! in_array( $name, [ 'nonce', 'mark' ], true ) || isset( $values[ $name ] ) || $value === null ) {
            stop( 400 );
        }
        $values[ $name ] = urldecode( $value );
    }
    if ( ! preg_match( '/\A[0-9a-f]{32}\z/i', $values['nonce'] ?? '' )
        || ! in_array( $values['mark'] ?? '', [ '0', '1', '2' ], true ) ) {
        stop( 400 );
    }
    return [ $values['nonce'], $values['mark'] ];
}

function local_path( string $path ): bool {
    return strlen( $path ) <= 2048 && preg_match( '~\A/(?!/)[\x21-\x7e]*\z~', $path )
        && ! str_contains( $path, '\\' ) && ! preg_match( '~\A/%(?:2f|5c)~i', $path );
}

function gate( bool $check ): void {
    if ( headers_sent() ) {
        exit;
    }
    no_cache();
    $method = $_SERVER['REQUEST_METHOD'];
    if ( $check ? $method !== 'POST' : ! in_array( $method, [ 'GET', 'HEAD' ], true ) ) {
        header( $check ? 'Allow: POST' : 'Allow: GET, HEAD' );
        stop( 405 );
    }
    if ( setup_problems() ) {
        stop();
    }
    $target = wp_unslash( $_SERVER['REQUEST_URI'] );
    if ( ! local_path( $target ) || ( $check && $target !== CHECK ) ) {
        stop( 400 );
    }
    [ $nonce, $mark ] = $check ? answer() : [ '', '' ];
    $cookie = $_COOKIE[ COOKIE ] ?? '';
    $payload = wp_json_encode( [
        'method'    => $method,
        'target'    => $target,
        'kind'      => $check ? 'check' : 'page',
        'userAgent' => wp_unslash( $_SERVER['HTTP_USER_AGENT'] ?? '' ),
        'brands'    => wp_unslash( $_SERVER['HTTP_SEC_CH_UA'] ?? '' ),
        'site'      => wp_unslash( $_SERVER['HTTP_SEC_FETCH_SITE'] ?? '' ),
        'cookie'    => is_string( $cookie ) && preg_match( '/\A[0-9a-f]{32}\z/i', $cookie ) ? $cookie : '',
        'nonce'     => $nonce,
        'mark'      => $mark,
    ] );
    if ( ! is_string( $payload ) || strlen( $payload ) > 16384 ) {
        stop( 400 );
    }

    // Only this loopback process should receive the service credential.
    $curl = curl_init( SERVICE );
    $headers = [];
    $body = '';
    if ( ! $curl || ! curl_setopt_array( $curl, [
        CURLOPT_PROXY          => '',
        CURLOPT_FOLLOWLOCATION => false,
        CURLOPT_CONNECTTIMEOUT_MS => 500,
        CURLOPT_TIMEOUT_MS     => 2500,
        CURLOPT_POST           => true,
        CURLOPT_POSTFIELDS     => $payload,
        CURLOPT_HTTPHEADER     => [ 'Content-Type: application/json', 'Authorization: Bearer ' . key_value() ],
        CURLOPT_HEADERFUNCTION => static function ( $handle, $line ) use ( &$headers ) {
            if ( str_starts_with( $line, 'HTTP/' ) ) {
                $headers = [];
            } elseif ( str_contains( $line, ':' ) ) {
                [ $name, $value ] = explode( ':', $line, 2 );
                $headers[ strtolower( $name ) ] = trim( $value );
            }
            return strlen( $line );
        },
        CURLOPT_WRITEFUNCTION => static function ( $handle, $chunk ) use ( &$body ) {
            if ( strlen( $body ) + strlen( $chunk ) > 131072 ) {
                return 0;
            }
            $body .= $chunk;
            return strlen( $chunk );
        },
    ] ) || ! curl_exec( $curl ) ) {
        stop();
    }
    $status = curl_getinfo( $curl, CURLINFO_RESPONSE_CODE );
    if ( $status === 204 && ! $check ) {
        return;
    }
    if ( ! in_array( $status, [ 200, 303, 400, 403, 409, 429, 503 ], true )
        || ( $status === 303 && ! local_path( $headers['location'] ?? '' ) ) ) {
        stop();
    }
    foreach ( $headers as $value ) {
        if ( preg_match( '/[\x00-\x1f\x7f]/', $value ) ) {
            stop();
        }
    }
    status_header( $status );
    header( 'X-Content-Type-Options: nosniff' );
    if ( isset( $headers['set-cookie'] ) ) {
        if ( ! str_starts_with( $headers['set-cookie'], COOKIE . '=' ) ) {
            stop();
        }
        header( 'Set-Cookie: ' . $headers['set-cookie'], false );
    }
    foreach ( [ 'Content-Type', 'Content-Security-Policy', 'Retry-After', 'X-Robots-Tag' ] as $name ) {
        if ( isset( $headers[ strtolower( $name ) ] ) ) {
            header( $name . ': ' . $headers[ strtolower( $name ) ] );
        }
    }
    if ( $status === 303 ) {
        header( 'Location: ' . $headers['location'], true, 303 );
    }
    if ( $method !== 'HEAD' ) {
        // The trusted service returns a complete standalone document.
        echo $body;
    }
    exit;
}

add_action( 'parse_request', static function () {
    if ( get_option( OPTION, [] ) && explode( '?', wp_unslash( $_SERVER['REQUEST_URI'] ) )[0] === CHECK ) {
        gate( true );
    }
}, 0 );

add_action( 'template_redirect', static function () {
    if ( ( is_page() || is_home() ) && in_array( get_queried_object_id(), get_option( OPTION, [] ), true ) ) {
        gate( false );
    }
}, 0 );

if ( is_admin() ) {
    require __DIR__ . '/settings.php';
}
